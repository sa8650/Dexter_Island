namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Minimal result type used by services that can fail in expected ways without
/// throwing. Keeps control flow explicit and testable.
/// </summary>
/// <typeparam name="T">Type of the success value.</typeparam>
public readonly struct OperationResult<T>
{
    internal OperationResult(bool isSuccess, T? value, string? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    /// <summary>True when the operation completed.</summary>
    public bool IsSuccess { get; }

    /// <summary>Result value, only meaningful when <see cref="IsSuccess"/> is true.</summary>
    public T? Value { get; }

    /// <summary>Human readable failure reason, only meaningful when <see cref="IsSuccess"/> is false.</summary>
    public string? Error { get; }

    /// <summary>Returns <see cref="Value"/> or throws when the operation failed.</summary>
    public T GetValueOrThrow() => IsSuccess
        ? Value!
        : throw new InvalidOperationException(Error);
}

/// <summary>Factory helpers for <see cref="OperationResult{T}"/>.</summary>
public static class OperationResult
{
    /// <summary>Creates a successful result.</summary>
    /// <typeparam name="T">Type of the produced value.</typeparam>
    /// <param name="value">Value produced by the operation.</param>
    public static OperationResult<T> Success<T>(T value) => new(true, value, null);

    /// <summary>Creates a failed result.</summary>
    /// <typeparam name="T">Type of the value the operation would have produced.</typeparam>
    /// <param name="error">Reason the operation failed.</param>
    public static OperationResult<T> Failure<T>(string error) =>
        new(false, default, string.IsNullOrWhiteSpace(error) ? "Unknown error." : error);

    /// <summary>Creates a successful flag result.</summary>
    public static OperationResult<bool> Ok() => Success(true);

    /// <summary>Creates a failed flag result.</summary>
    /// <param name="error">Reason the operation failed.</param>
    public static OperationResult<bool> Fail(string error) => Failure<bool>(error);
}
