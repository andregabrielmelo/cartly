namespace Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;

/// <summary>An invitation that's no longer open (expired, revoked or used up) was used. The same message answers every unusable token, so it can't be used to probe tokens. Web's <c>DomainExceptionMiddleware</c> answers it with 404 rather than 409.</summary>
public sealed class InvitationNotUsableException : DomainException
{
    public const string DefaultMessage = "This invitation is not valid. Ask for a new one.";

    public InvitationNotUsableException()
        : base(DefaultMessage) { }
}
