using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

public class ListInvitationUse
{
    private static readonly byte[] TokenHash = [1, 2, 3];

    private static ListInvitation Link(int maxUses = 1) =>
        ListInvitation.Create(
            "t0ken",
            TokenHash,
            ShoppingListId.New(),
            Owner,
            null,
            null,
            maxUses,
            Now
        );

    [Fact]
    public void CanBeUsedUpToItsMaximum()
    {
        var invitation = Link(maxUses: 2);

        invitation.Use(Now);
        invitation.Use(Now);

        Should.Throw<InvitationNotUsableException>(() => invitation.Use(Now));
    }

    [Fact]
    public void IsNotUsableOnceExpired()
    {
        Should.Throw<InvitationNotUsableException>(() => Link().Use(Now.AddDays(7)));
    }

    [Fact]
    public void IsNotUsableOnceRevoked()
    {
        var invitation = Link();

        invitation.Revoke(Now);

        Should.Throw<InvitationNotUsableException>(() => invitation.Use(Now));
    }

    [Fact]
    public void AllowsOnlyTheInviteesEmail()
    {
        var invitation = ListInvitation.Create(
            "t0ken",
            TokenHash,
            ShoppingListId.New(),
            Owner,
            EmailAddress.Create("bea@example.com"),
            null,
            null,
            Now
        );

        invitation.AllowsEmail(EmailAddress.Create("BEA@example.com")).ShouldBeTrue();
        invitation.AllowsEmail(EmailAddress.Create("eve@example.com")).ShouldBeFalse();
        invitation.AllowsEmail(null).ShouldBeFalse();
        Link().AllowsEmail(EmailAddress.Create("anyone@example.com")).ShouldBeTrue();
    }
}
