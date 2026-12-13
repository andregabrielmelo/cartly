namespace Cartly.Core.Exceptions;

/// <summary>
/// An aggregate refused an action because of a business rule, such as a list that's already
/// full (ADR 032). Thrown by the domain; the message is written for the user, because Web's
/// <c>DomainExceptionMiddleware</c> answers it as the problem details' <c>detail</c> of a
/// 409 Conflict (or 404 for the not-found exceptions it lists). Each rule gets its own
/// sealed exception in its aggregate's <c>Exceptions/</c> folder.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message)
        : base(message) { }

    protected DomainException(string message, Exception innerException)
        : base(message, innerException) { }
}
