using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListMembers
{
    [Fact]
    public void AddsAMember()
    {
        var list = New();

        list.AddMember(Other, Now).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBe(ShoppingListRole.Member);
        list.Members.ShouldHaveSingleItem().JoinedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void IsIdempotent()
    {
        var list = New();
        list.AddMember(Other, Now);

        list.AddMember(Other, Now.AddDays(1)).IsSuccess.ShouldBeTrue();
        list.AddMember(Owner, Now).IsSuccess.ShouldBeTrue();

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

        list.AddMember(UserId.From(999), Now).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void RemovesAMemberAndTheirAccess()
    {
        var list = New();
        list.AddMember(Other, Now);

        list.RemoveMember(Other).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBeNull();
    }

    [Fact]
    public void NeverRemovesTheOwner()
    {
        New().RemoveMember(Owner).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void HasNoRoleForStrangers()
    {
        New().RoleOf(Other).ShouldBeNull();
        New().RoleOf(null).ShouldBeNull();
    }
}
