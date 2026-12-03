namespace Cartly.Core.Aggregates.ListInvitationAggregate;

[ValueObject<Guid>]
public readonly partial struct ListInvitationId
{
    public static ListInvitationId New() => From(Guid.CreateVersion7());

    private static Validation Validate(Guid value) =>
        value == Guid.Empty
            ? Validation.Invalid("An invitation id can't be empty.")
            : Validation.Ok;
}
