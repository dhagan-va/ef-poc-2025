namespace EDI837.Common.Models;

/// <summary>
/// Serves as the common return <see cref="Type"/> for most calls within this application
/// </summary>
public class Result
{
    protected Result(IEnumerable<string>? errors = null, Exception? exception = null)
    {
        Errors = errors?.ToArray() ?? [];
        Exception = exception;
        IsFailure = errors is not null;
    }

    public bool IsFailure { get; }

    /// <summary>
    /// Holds one or more error messages returned from a failed service call
    /// </summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    /// If an error message came from an <see cref="Exception"/>, it will be available in this property
    /// </summary>
    public Exception? Exception { get; }

    /// <summary>
    /// Create a successful result with no return data
    /// </summary>
    public static Result Success() => new();

    /// <summary>
    /// Create a failed result with a provided list of error messages
    /// </summary>
    public static Result Failure(IEnumerable<string> errors) => new(errors);

    /// <summary>
    /// Create a failed result from a provided <see cref="Exception"/>
    /// </summary>
    public static Result Failure(Exception ex) => new([ex.Message], ex);

    /// <summary>
    /// Create a successful result containing <see cref="{T}"/> data
    /// </summary>
    public static Result<T> Success<T>(T value) => new(value);

    /// <summary>
    /// Created a failed result of type <see cref="{T}"/> with
    /// a provided list of error messages
    /// </summary>
    public static Result<T> Failure<T>(IEnumerable<string> errors) => new(errors);

    /// <summary>
    /// Created a failed result of type <see cref="{T}"/> from
    /// a provided <see cref="Exception"/>
    /// </summary>
    public static Result<T> Failure<T>(Exception ex) => new([ex.Message], ex);
}

/// <summary>
/// A result that holds an arbitrary value of <seealso cref="{T}"/>
/// </summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T value) => _value = value;

    internal Result(IEnumerable<string> errors, Exception? ex = null)
        : base(errors, ex) { }

    /// <summary>
    /// The returned data of type <see cref="{T}"/>
    /// <para>
    /// Throws an exception if attempting to retrieve the value from
    /// a failed result
    /// </para>
    /// </summary>
    public T Value => IsFailure
        ? throw new InvalidOperationException("A failed result has no value.")
        : _value!;
}