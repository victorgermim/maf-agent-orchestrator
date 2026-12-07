namespace MafOrchestrator.Core.Domain.Exceptions;

/// <summary>
/// Raised when domain invariants or configuration validation rules fail.
/// </summary>
public sealed class DomainValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public DomainValidationException(string message)
        : base(message)
    {
        Errors = [message];
    }

    public DomainValidationException(IEnumerable<string> errors)
        : base(string.Join("; ", errors))
    {
        Errors = errors.ToList();
        if (Errors.Count == 0)
        {
            Errors = ["Validation failed."];
        }
    }
}
