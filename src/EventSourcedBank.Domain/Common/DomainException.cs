namespace EventSourcedBank.Domain.Common;

/// <summary>
/// Thrown when a business rule is violated (e.g. insufficient funds, closed account).
/// Distinct from infrastructure exceptions so the API layer can map to 400-series responses.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
