using System.Globalization;

namespace DesktopControlCenter.Productivity.Calculator;

/// <summary>Arithmetic operator supported by the calculator.</summary>
public enum CalculatorOperator
{
    /// <summary>Addition.</summary>
    Add = 0,

    /// <summary>Subtraction.</summary>
    Subtract = 1,

    /// <summary>Multiplication.</summary>
    Multiply = 2,

    /// <summary>Division.</summary>
    Divide = 3,
}

/// <summary>Outcome of a calculator key press.</summary>
public enum CalculatorStatus
{
    /// <summary>Input accepted.</summary>
    Ok = 0,

    /// <summary>Input was rejected (for example a second decimal point).</summary>
    Rejected = 1,

    /// <summary>Division by zero was attempted.</summary>
    DivideByZero = 2,

    /// <summary>The result overflowed or became not-a-number.</summary>
    Overflow = 3,
}

/// <summary>
/// Deterministic calculator state machine used by the calculator view.
/// </summary>
/// <remarks>
/// Kept free of UI concerns so every key sequence can be tested directly. The
/// engine uses <see cref="decimal"/> for predictable base-10 results.
/// </remarks>
public sealed class CalculatorEngine
{
    private decimal _accumulator;
    private CalculatorOperator? _pendingOperator;
    private string _entry = "0";
    private bool _entryIsFresh = true;
    private bool _error;

    /// <summary>Current display text.</summary>
    public string Display => _error ? "Error" : _entry;

    /// <summary>True when the engine is showing an error and must be cleared.</summary>
    public bool HasError => _error;

    /// <summary>Expression preview such as <c>12 + </c>.</summary>
    public string Expression => _pendingOperator is null
        ? string.Empty
        : $"{Format(_accumulator)} {SymbolFor(_pendingOperator.Value)}";

    /// <summary>Clears everything.</summary>
    public void Clear()
    {
        _accumulator = 0;
        _pendingOperator = null;
        _entry = "0";
        _entryIsFresh = true;
        _error = false;
    }

    /// <summary>Clears only the current entry, keeping any pending operation.</summary>
    public void ClearEntry()
    {
        _entry = "0";
        _entryIsFresh = true;
        _error = false;
    }

    /// <summary>Appends a digit.</summary>
    /// <param name="digit">Digit character 0..9.</param>
    public CalculatorStatus AppendDigit(char digit)
    {
        if (digit is < '0' or > '9')
        {
            return CalculatorStatus.Rejected;
        }

        ResetErrorIfNeeded();

        if (_entryIsFresh)
        {
            _entry = digit == '0' ? "0" : digit.ToString(CultureInfo.InvariantCulture);
            // Typing further digits after a bare zero is still allowed, but the
            // leading zero is replaced rather than accumulated.
            _entryIsFresh = false;
            return CalculatorStatus.Ok;
        }

        if (_entry == "0")
        {
            _entry = digit.ToString(CultureInfo.InvariantCulture);
            return CalculatorStatus.Ok;
        }

        if (Volatile.Read(ref _entry).Length >= 18)
        {
            return CalculatorStatus.Rejected;
        }

        _entry += digit;
        return CalculatorStatus.Ok;
    }

    /// <summary>Appends a decimal separator.</summary>
    public CalculatorStatus AppendDecimalPoint()
    {
        ResetErrorIfNeeded();

        if (_entryIsFresh)
        {
            _entry = "0.";
            _entryIsFresh = false;
            return CalculatorStatus.Ok;
        }

        if (_entry.Contains('.', StringComparison.Ordinal))
        {
            return CalculatorStatus.Rejected;
        }

        _entry += ".";
        return CalculatorStatus.Ok;
    }

    /// <summary>Removes the last character of the current entry.</summary>
    public void Backspace()
    {
        ResetErrorIfNeeded();

        if (_entryIsFresh)
        {
            _entry = "0";
            return;
        }

        if (_entry.Length <= 1)
        {
            _entry = "0";
            _entryIsFresh = true;
            return;
        }

        char last = _entry[^1];
        _entry = _entry[..^1];
        if (_entry is "-" or "")
        {
            _entry = "0";
            _entryIsFresh = true;
        }
        else if (last == '.' && _entry.EndsWith('-'))
        {
            _entry = "0";
            _entryIsFresh = true;
        }
    }

    /// <summary>Toggles the sign of the current entry.</summary>
    public void ToggleSign()
    {
        ResetErrorIfNeeded();

        if (decimal.TryParse(_entry, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
        {
            _entry = Format(-value);
        }
    }

    /// <summary>Applies a unary percentage to the current entry.</summary>
    public void Percent()
    {
        ResetErrorIfNeeded();

        if (decimal.TryParse(_entry, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value))
        {
            _entry = Format(value / 100m);
            _entryIsFresh = true;
        }
    }

    /// <summary>
    /// Chooses an operator, resolving any pending operation first.
    /// </summary>
    /// <param name="op">Operator to apply.</param>
    public CalculatorStatus SetOperator(CalculatorOperator op)
    {
        ResetErrorIfNeeded();

        if (!TryParseEntry(out decimal current))
        {
            return CalculatorStatus.Rejected;
        }

        if (_pendingOperator is { } pending && !_entryIsFresh)
        {
            CalculatorStatus status = Apply(pending, _accumulator, current, out decimal result);
            if (status != CalculatorStatus.Ok)
            {
                _error = true;
                return status;
            }

            // Chained division by zero must surface, not be swallowed.
            _accumulator = result;
            _entry = Format(result);
        }
        else
        {
            _accumulator = current;
        }

        _pendingOperator = op;
        _entryIsFresh = true;
        return CalculatorStatus.Ok;
    }

    /// <summary>Resolves the pending operation and shows the result.</summary>
    public CalculatorStatus Evaluate()
    {
        ResetErrorIfNeeded();

        if (_pendingOperator is not { } pending || !TryParseEntry(out decimal current))
        {
            _entryIsFresh = true;
            return CalculatorStatus.Ok;
        }

        CalculatorStatus status = Apply(pending, _accumulator, current, out decimal result);
        if (status != CalculatorStatus.Ok)
        {
            _error = true;
            _pendingOperator = null;
            return status;
        }

        _accumulator = result;
        _entry = Format(result);
        _pendingOperator = null;
        _entryIsFresh = true;
        return CalculatorStatus.Ok;
    }

    /// <summary>Writes a complete number into the entry, replacing its contents.</summary>
    /// <param name="value">Value to display.</param>
    public void SetEntry(decimal value)
    {
        _entry = Format(value);
        _entryIsFresh = true;
        _error = false;
    }

    private static CalculatorStatus Apply(CalculatorOperator op, decimal left, decimal right, out decimal result)
    {
        result = 0;
        try
        {
            switch (op)
            {
                case CalculatorOperator.Add:
                    result = left + right;
                    break;
                case CalculatorOperator.Subtract:
                    result = left - right;
                    break;
                case CalculatorOperator.Multiply:
                    result = left * right;
                    break;
                case CalculatorOperator.Divide:
                    if (right == 0)
                    {
                        return CalculatorStatus.DivideByZero;
                    }

                    result = left / right;
                    break;
                default:
                    return CalculatorStatus.Rejected;
            }

            if (decimal.IsNaN(result) || decimal.IsInfinity(result))
            {
                return CalculatorStatus.Overflow;
            }

            return CalculatorStatus.Ok;
        }
        catch (OverflowException)
        {
            return CalculatorStatus.Overflow;
        }
    }

    private bool TryParseEntry(out decimal value) =>
        decimal.TryParse(_entry, NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private void ResetErrorIfNeeded()
    {
        if (!_error)
        {
            return;
        }

        Clear();
    }

    private static string SymbolFor(CalculatorOperator op) => op switch
    {
        CalculatorOperator.Add => "+",
        CalculatorOperator.Subtract => "−",
        CalculatorOperator.Multiply => "×",
        CalculatorOperator.Divide => "÷",
        _ => string.Empty,
    };

    private static string Format(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);
}
