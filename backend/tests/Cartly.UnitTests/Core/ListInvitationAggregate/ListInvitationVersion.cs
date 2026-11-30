using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

/// <summary>
/// The invitation's version (<c>IOptimisticLock</c>, ADR 024): each use and the first revocation
/// call <c>IncreaseVersion()</c>, so two people racing for its last use conflict.
/// </summary>
public class ListInvitationVersion
{
    private static ListInvitation Link(int maxUses = 2) =>
        ListInvitation
            .Create([1, 2, 3], ShoppingListId.New(), Owner, null, null, maxUses, Now)
            .Value;

    [Fact]
    public void StartsAtOne()
    {
        Link().Version.ShouldBe(1);
    }

    [Fact]
    public void IncreasesWithEachUse()
    {
        var invitation = Link();

        invitation.Use(Now);
        invitation.Use(Now);

        invitation.Version.ShouldBe(3);
    }

    [Fact]
    public void StaysTheSameWhenAUseIsRefused()
    {
        var invitation = Link(maxUses: 1);
        invitation.Use(Now);

        invitation.Use(Now).IsSuccess.ShouldBeFalse();

        invitation.Version.ShouldBe(2);
    }

    [Fact]
    public void IncreasesWhenRevokedButNotWhenRevokedAgain()
    {
        var invitation = Link();

        invitation.Revoke(Now);
        invitation.Revoke(Now.AddMinutes(1));

        invitation.Version.ShouldBe(2);
        invitation.RevokedAtUtc.ShouldBe(Now);
    }
}
