using DesktopControlCenter.Productivity.Calculator;
using Xunit;

namespace DesktopControlCenter.Productivity.Tests;

/// <summary>Key-sequence tests for the calculator state machine.</summary>
public sealed class CalculatorEngineTests
{
    private static CalculatorEngine Type(params string[] tokens)
    {
        CalculatorEngine engine = new();
        foreach (string token in tokens)
        {
            foreach (char c in token)
            {
                if (char.IsDigit(c))
                {
                    engine.AppendDigit(c);
                }
                else if (c == '.')
                {
                    engine.AppendDecimalPoint();
                }
            }
        }

        return engine;
    }

    [Fact]
    public void Addition_ProducesCorrectResult()
    {
        CalculatorEngine engine = new();
        engine.AppendDigit('1');
        engine.AppendDigit('2');
        engine.SetOperator(CalculatorOperator.Add);
        engine.AppendDigit('8');
        engine.Evaluate();

        Assert.Equal("20", engine.Display);
    }

    [Fact]
    public void Division_ByZeroReportsError()
    {
        CalculatorEngine engine = new();
        engine.AppendDigit('5');
        engine.SetOperator(CalculatorOperator.Divide);
        engine.AppendDigit('0');

        CalculatorStatus status = engine.Evaluate();

        Assert.Equal(CalculatorStatus.DivideByZero, status);
        Assert.True(engine.HasError);
        Assert.Equal("Error", engine.Display);
    }

    [Fact]
    public void DecimalEntry_IsSupported()
    {
        CalculatorEngine engine = Type("1", ".", "5");
        engine.SetOperator(CalculatorOperator.Multiply);
        engine.AppendDigit('2');
        engine.Evaluate();

        Assert.Equal("3", engine.Display);
    }

    [Fact]
    public void SecondDecimalPoint_IsRejected()
    {
        CalculatorEngine engine = Type("1.5");

        Assert.Equal(CalculatorStatus.Rejected, engine.AppendDecimalPoint());
    }

    [Fact]
    public void LeadingZeros_AreReplaced()
    {
        CalculatorEngine engine = Type("0007");

        Assert.Equal("7", engine.Display);
    }

    [Fact]
    public void Backspace_RemovesLastCharacter()
    {
        CalculatorEngine engine = Type("123");
        engine.Backspace();

        Assert.Equal("12", engine.Display);
    }

    [Fact]
    public void Backspace_OnSingleDigitReturnsZero()
    {
        CalculatorEngine engine = Type("5");
        engine.Backspace();

        Assert.Equal("0", engine.Display);
    }

    [Fact]
    public void Clear_ResetsEverything()
    {
        CalculatorEngine engine = Type("99");
        engine.SetOperator(CalculatorOperator.Add);
        engine.Clear();

        Assert.Equal("0", engine.Display);
        Assert.Equal(string.Empty, engine.Expression);
    }

    [Fact]
    public void ChainedOperations_ResolveLeftToRight()
    {
        CalculatorEngine engine = new();
        engine.AppendDigit('5');
        engine.SetOperator(CalculatorOperator.Add);
        engine.AppendDigit('3');
        engine.SetOperator(CalculatorOperator.Multiply);
        engine.AppendDigit('2');
        engine.Evaluate();

        // (5 + 3) * 2
        Assert.Equal("16", engine.Display);
    }

    [Fact]
    public void ToggleSign_NegatesEntry()
    {
        CalculatorEngine engine = Type("42");
        engine.ToggleSign();

        Assert.Equal("-42", engine.Display);
    }

    [Fact]
    public void Percent_DividesByHundred()
    {
        CalculatorEngine engine = Type("50");
        engine.Percent();

        Assert.Equal("0.5", engine.Display);
    }

    [Fact]
    public void ErrorState_IsClearedByNextDigit()
    {
        CalculatorEngine engine = new();
        engine.AppendDigit('1');
        engine.SetOperator(CalculatorOperator.Divide);
        engine.AppendDigit('0');
        engine.Evaluate();
        Assert.True(engine.HasError);

        engine.AppendDigit('7');

        Assert.False(engine.HasError);
        Assert.Equal("7", engine.Display);
    }

    [Fact]
    public void LargeResult_OverflowReportsOverflow()
    {
        CalculatorEngine engine = new();
        engine.SetEntry(decimal.MaxValue);
        engine.SetOperator(CalculatorOperator.Multiply);
        engine.SetEntry(2);

        Assert.Equal(CalculatorStatus.Overflow, engine.Evaluate());
    }
}
