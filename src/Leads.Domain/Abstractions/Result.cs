namespace Leads.Domain.Abstractions;

/// <summary>Lets generic code (e.g. a validation pipeline) build a failed result of a known type.</summary>
public interface IFailureFactory<out TSelf>
    where TSelf : IFailureFactory<TSelf>
{
    static abstract TSelf FromError(DomainError domainError);
}

public class Result : IFailureFactory<Result>
{
    protected Result(DomainError? error) => Error = error;

    public DomainError? Error { get; }

    public bool IsSuccess => Error is null;

    public bool IsFailure => !IsSuccess;

    public static Result Success() => new(null);

    /// <summary>Explicit form of the implicit conversion, needed when TValue is an interface.</summary>
    public static Result<TValue> Success<TValue>(TValue value) => Result<TValue>.FromValue(value);

    public static Result Failure(DomainError error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    static Result IFailureFactory<Result>.FromError(DomainError domainError) => Failure(domainError);

    public static implicit operator Result(DomainError error) => Failure(error);
}

public sealed class Result<TValue> : Result, IFailureFactory<Result<TValue>>
{
    private readonly TValue? _value;

    private Result(TValue value) : base(null) => _value = value;

    private Result(DomainError error) : base(error) { }

    /// <summary>The value of a successful result. Reading it from a failure is a programming error.</summary>
    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot read the value of a failed result ({Error!.Code}).");

    internal static Result<TValue> FromValue(TValue value) => new(value);

    static Result<TValue> IFailureFactory<Result<TValue>>.FromError(DomainError domainError) =>
        new(domainError ?? throw new ArgumentNullException(nameof(domainError)));

    public static implicit operator Result<TValue>(TValue value) => new(value);

    public static implicit operator Result<TValue>(DomainError error) =>
        new(error ?? throw new ArgumentNullException(nameof(error)));
}
