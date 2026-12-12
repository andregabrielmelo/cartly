namespace Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;

/// <summary>
/// An invitation was created to last no time or longer than <see cref="ListInvitation.MaxLifetime"/>.
/// The request validator refuses the same input first, with its field.
/// </summary>
public sealed class InvitationLifetimeOutOfRangeException : DomainException
{
    public const string DefaultMessage = "An invitation lasts from 1 to 30 days.";

    public InvitationLifetimeOutOfRangeException()
        : base(DefaultMessage) { }

    public InvitationLifetimeOutOfRangeException(string message)
        : base(message) { }
}
