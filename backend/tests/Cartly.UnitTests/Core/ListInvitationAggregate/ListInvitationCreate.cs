using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

public class ListInvitationCreate
{
    private static readonly ShoppingListId ListId = ShoppingListId.New();

    private static (ListInvitation Invitation, string Token) Link(int? maxUses = null) =>
        ListInvitation
            .Create(ListId, Owner, ShoppingListRole.Editor, null, null, maxUses, Now)
            .Value;

    [Fact]
    public void KeepsOnlyTheTokensHash()
    {
        var (invitation, token) = Link();

        Convert
            .FromBase64String(
                token.Replace('-', '+').Replace('_', '/')
                    + new string('=', (4 - token.Length % 4) % 4)
            )
            .Length.ShouldBe(ListInvitation.TokenBytes);
        invitation.TokenHash.ShouldBe(ListInvitation.HashToken(token));
        invitation.TokenHash.ShouldNotBe(System.Text.Encoding.UTF8.GetBytes(token));
    }

    [Fact]
    public void MakesADifferentTokenEachTime()
    {
        Link().Token.ShouldNotBe(Link().Token);
    }

    [Fact]
    public void LastsSevenDaysByDefault()
    {
        Link().Invitation.ExpiresAtUtc.ShouldBe(Now.AddDays(7));
    }

    [Fact]
    public void MakesAnEmailInvitationSingleUse()
    {
        var (invitation, _) = ListInvitation
            .Create(
                ListId,
                Owner,
                ShoppingListRole.Viewer,
                new EmailAddress("Bea@Example.com"),
                null,
                5,
                Now
            )
            .Value;

        invitation.MaxUses.ShouldBe(1);
        invitation.InviteeEmail.ShouldBe("bea@example.com");
    }

    [Fact]
    public void RefusesToMakeAnOwner()
    {
        ListInvitation
            .Create(ListId, Owner, ShoppingListRole.Owner, null, null, null, Now)
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void RefusesALifetimeOutsideOneToThirtyDays(int days)
    {
        ListInvitation
            .Create(
                ListId,
                Owner,
                ShoppingListRole.Viewer,
                null,
                TimeSpan.FromDays(days),
                null,
                Now
            )
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RefusesMoreThanTwentyUses()
    {
        ListInvitation
            .Create(ListId, Owner, ShoppingListRole.Viewer, null, null, 21, Now)
            .Status.ShouldBe(ResultStatus.Invalid);
    }
}
