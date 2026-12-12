using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

public class ListInvitationCreate
{
    private static readonly ShoppingListId ListId = ShoppingListId.New();

    private static readonly byte[] TokenHash = [1, 2, 3];

    private static ListInvitation Link(int? maxUses = null) =>
        ListInvitation.Create(TokenHash, ListId, Owner, null, null, maxUses, Now).ShouldSucceed();

    [Fact]
    public void KeepsTheTokenHashItIsGiven()
    {
        Link().TokenHash.ShouldBe(TokenHash);
    }

    [Fact]
    public void LastsSevenDaysByDefault()
    {
        Link().ExpiresAtUtc.ShouldBe(Now.AddDays(7));
    }

    [Fact]
    public void MakesAnEmailInvitationSingleUse()
    {
        var invitation = ListInvitation
            .Create(TokenHash, ListId, Owner, new EmailAddress("Bea@Example.com"), null, 5, Now)
            .ShouldSucceed();

        invitation.MaxUses.ShouldBe(1);
        invitation.InviteeEmail.ShouldBe("bea@example.com");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void RefusesALifetimeOutsideOneToThirtyDays(int days)
    {
        ListInvitation
            .Create(TokenHash, ListId, Owner, null, TimeSpan.FromDays(days), null, Now)
            .ShouldFailWith(ErrorType.Validation);
    }

    [Fact]
    public void RefusesMoreThanTwentyUses()
    {
        ListInvitation
            .Create(TokenHash, ListId, Owner, null, null, 21, Now)
            .ShouldFailWith(ErrorType.Validation);
    }
}
