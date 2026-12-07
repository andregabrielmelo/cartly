using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListMembers
{
    [Fact]
    public void AddsAMember()
    {
        var list = New();

        list.AddMember(Other, Now);

        list.RoleOf(Other).ShouldBe(ShoppingListRole.Member);
        list.Members.ShouldHaveSingleItem().JoinedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void IsIdempotent()
    {
        var list = New();
        list.AddMember(Other, Now);

        list.AddMember(Other, Now.AddDays(1));
        list.AddMember(Owner, Now);

        list.Members.ShouldHaveSingleItem().JoinedAtUtc.ShouldBe(Now);
        list.RoleOf(Owner).ShouldBe(ShoppingListRole.Owner);
    }

    [Fact]
    public void RefusesMoreThanTheMaximum()
    {
        var list = New();
        for (var i = 0; i < ShoppingList.MaxMembers; i++)
        {
            list.AddMember(UserId.From(100 + i), Now);
        }

        Should.Throw<TooManyMembersException>(() => list.AddMember(UserId.From(999), Now));
    }

    [Fact]
    public void RemovesAMemberAndTheirAccess()
    {
        var list = New();
        list.AddMember(Other, Now);

        list.RemoveMember(Other);

        list.RoleOf(Other).ShouldBeNull();
    }

    [Fact]
    public void NeverRemovesTheOwner()
    {
        Should.Throw<OwnerCannotLeaveException>(() => New().RemoveMember(Owner));
    }

    [Fact]
    public void HasNoRoleForStrangers()
    {
        New().RoleOf(Other).ShouldBeNull();
        New().RoleOf(null).ShouldBeNull();
    }
}
