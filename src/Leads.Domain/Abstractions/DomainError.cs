namespace Leads.Domain.Abstractions;

public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
}

/// <summary>An expected business failure. Unexpected failures remain exceptions.</summary>
public sealed record DomainError(string Code, string Description, ErrorType Type)
{
    public static DomainError Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static DomainError NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static DomainError Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
}
