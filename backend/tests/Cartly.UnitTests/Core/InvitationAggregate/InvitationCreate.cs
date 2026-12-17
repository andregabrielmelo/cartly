using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Exceptions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.InvitationAggregate;

public class InvitationCreate
{
    private static readonly byte[] TokenHash = [1, 2, 3];

    private static Invitation Link(int? maxUses = null) =>
        Invitation.Create(TokenHash, Owner, null, null, maxUses, Now);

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
        var bea = EmailAddress.From("bea@example.com");
        var invitation = Invitation.Create(TokenHash, Owner, bea, null, 5, Now);

        invitation.MaxUses.ShouldBe(1);
        invitation.InviteeEmail.ShouldBe(bea);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void RefusesALifetimeOutsideOneToThirtyDays(int days)
    {
        Should.Throw<InvitationLifetimeOutOfRangeException>(() =>
            Invitation.Create(TokenHash, Owner, null, TimeSpan.FromDays(days), null, Now)
        );
    }

    [Fact]
    public void RefusesMoreThanTwentyUses()
    {
        Should.Throw<InvitationUsesOutOfRangeException>(() =>
            Invitation.Create(TokenHash, Owner, null, null, 21, Now)
        );
    }
}
