using Cartly.Core.Aggregates.InvitationAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListInvitations
{
    [Fact]
    public void AddsAnInvitation()
    {
        var list = New();
        var invitationId = InvitationId.New();

        list.AddInvitation(invitationId);

        list.HasInvitation(invitationId).ShouldBeTrue();
        var link = list.Invitations.ShouldHaveSingleItem();
        link.ShoppingListId.ShouldBe(list.Id);
        link.InvitationId.ShouldBe(invitationId);
    }

    [Fact]
    public void IsIdempotent()
    {
        var list = New();
        var invitationId = InvitationId.New();
        list.AddInvitation(invitationId);

        list.AddInvitation(invitationId);

        list.Invitations.ShouldHaveSingleItem();
    }

    [Fact]
    public void HasNoInvitationOfAnotherList()
    {
        var other = New();
        var invitationId = InvitationId.New();
        other.AddInvitation(invitationId);

        New().HasInvitation(invitationId).ShouldBeFalse();
    }
}
