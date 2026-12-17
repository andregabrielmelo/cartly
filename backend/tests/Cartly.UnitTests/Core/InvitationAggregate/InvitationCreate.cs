using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Events;
using Cartly.Core.Aggregates.InvitationAggregate.Exceptions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.InvitationAggregate;

public class InvitationCreate
{
    private const string Token = "t0ken";

    private static readonly byte[] TokenHash = [1, 2, 3];

    private static Invitation Link(int? maxUses = null) =>
        Invitation.Create(Token, TokenHash, Owner, null, null, maxUses, Now);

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
        var bea = EmailAddress.Create("bea@example.com");
        var invitation = Invitation.Create(Token, TokenHash, Owner, bea, null, 5, Now);

        invitation.MaxUses.ShouldBe(1);
        invitation.InviteeEmail.ShouldBe(bea);
    }

    [Fact]
    public void RaisesInvitationCreatedWithTheToken()
    {
        var bea = EmailAddress.Create("bea@example.com");

        var invitation = Invitation.Create(Token, TokenHash, Owner, bea, null, 1, Now);

        invitation
            .DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<InvitationCreatedEvent>()
            .ShouldSatisfyAllConditions(
                raised => raised.InvitationId.ShouldBe(invitation.Id),
                raised => raised.InvitedBy.ShouldBe(Owner),
                raised => raised.InviteeEmail.ShouldBe(bea),
                raised => raised.Token.ShouldBe(Token),
                raised => raised.ExpiresAtUtc.ShouldBe(invitation.ExpiresAtUtc)
            );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void RefusesALifetimeOutsideOneToThirtyDays(int days)
    {
        Should.Throw<InvitationLifetimeOutOfRangeException>(() =>
            Invitation.Create(Token, TokenHash, Owner, null, TimeSpan.FromDays(days), null, Now)
        );
    }

    [Fact]
    public void RefusesMoreThanTwentyUses()
    {
        Should.Throw<InvitationUsesOutOfRangeException>(() =>
            Invitation.Create(Token, TokenHash, Owner, null, null, 21, Now)
        );
    }
}
