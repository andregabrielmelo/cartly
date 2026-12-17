using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Events;
using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

public class ListInvitationCreate
{
    private static readonly ShoppingListId ListId = ShoppingListId.New();

    private const string Token = "t0ken";

    private static readonly byte[] TokenHash = [1, 2, 3];

    private static ListInvitation Link(int? maxUses = null) =>
        ListInvitation.Create(Token, TokenHash, ListId, Owner, null, null, maxUses, Now);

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
        var invitation = ListInvitation.Create(Token, TokenHash, ListId, Owner, bea, null, 5, Now);

        invitation.MaxUses.ShouldBe(1);
        invitation.InviteeEmail.ShouldBe(bea);
    }

    [Fact]
    public void RaisesListInvitationCreatedWithTheToken()
    {
        var bea = EmailAddress.From("bea@example.com");

        var invitation = ListInvitation.Create(Token, TokenHash, ListId, Owner, bea, null, 1, Now);

        invitation
            .DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<ListInvitationCreatedEvent>()
            .ShouldSatisfyAllConditions(
                raised => raised.InvitationId.ShouldBe(invitation.Id),
                raised => raised.ShoppingListId.ShouldBe(ListId),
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
            ListInvitation.Create(
                Token,
                TokenHash,
                ListId,
                Owner,
                null,
                TimeSpan.FromDays(days),
                null,
                Now
            )
        );
    }

    [Fact]
    public void RefusesMoreThanTwentyUses()
    {
        Should.Throw<InvitationUsesOutOfRangeException>(() =>
            ListInvitation.Create(Token, TokenHash, ListId, Owner, null, null, 21, Now)
        );
    }
}
