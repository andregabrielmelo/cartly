namespace Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;

/// <summary>
/// An invitation was created to be used fewer than once or more than
/// <see cref="ListInvitation.MaxUsesLimit"/> times. The request validator refuses the same input
/// first, with its field.
/// </summary>
public sealed class InvitationUsesOutOfRangeException : DomainException
{
    public const string DefaultMessage = "An invitation can be used from 1 to 20 times.";

    public InvitationUsesOutOfRangeException()
        : base(DefaultMessage) { }

    public InvitationUsesOutOfRangeException(string message)
        : base(message) { }
}
