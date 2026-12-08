namespace Payani.BuildingBlocks.Domain;

/// <summary>A business rule was broken. Mapped to HTTP 422 by the API layer.</summary>
public class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
