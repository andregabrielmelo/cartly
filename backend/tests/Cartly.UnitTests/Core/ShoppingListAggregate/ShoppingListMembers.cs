using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListMembers
{
    [Fact]
    public void GivesTheOwnerAndMembersTheirRoles()
    {
        var list = Active();

        list.AddMember(Other, ShoppingListRole.Editor, Now);

        list.RoleOf(Owner).ShouldBe(ShoppingListRole.Owner);
        list.RoleOf(Other).ShouldBe(ShoppingListRole.Editor);
        list.RoleOf(UserId.From(99)).ShouldBeNull();
        list.RoleOf(null).ShouldBeNull();
    }

    [Fact]
    public void KeepsAnExistingRoleWhenAddedAgain()
    {
        var list = Active();
        list.AddMember(Other, ShoppingListRole.Viewer, Now);

        list.AddMember(Other, ShoppingListRole.Editor, Now).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBe(ShoppingListRole.Viewer);
        list.Members.Count.ShouldBe(1);
    }

    [Fact]
    public void NeverMakesTheOwnerAMember()
    {
        var list = Active();

        list.AddMember(Owner, ShoppingListRole.Viewer, Now);

        list.Members.ShouldBeEmpty();
        list.RoleOf(Owner).ShouldBe(ShoppingListRole.Owner);
    }

    [Fact]
    public void ChangesAMembersRole()
    {
        var list = Active();
        list.AddMember(Other, ShoppingListRole.Viewer, Now);

        list.ChangeMemberRole(Other, ShoppingListRole.Editor).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBe(ShoppingListRole.Editor);
    }

    [Fact]
    public void RefusesToMakeAMemberTheOwner()
    {
        var list = Active();
        list.AddMember(Other, ShoppingListRole.Viewer, Now);

        list.ChangeMemberRole(Other, ShoppingListRole.Owner).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RemovesAMemberAndSucceedsAgainOnceTheyreGone()
    {
        var list = Active();
        list.AddMember(Other, ShoppingListRole.Editor, Now);

        list.RemoveMember(Other).IsSuccess.ShouldBeTrue();
        list.RemoveMember(Other).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBeNull();
    }

    [Fact]
    public void KeepsTheOwner()
    {
        Active().RemoveMember(Owner).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void LeavesMembersOutOfACopy()
    {
        var list = Active();
        list.AddMember(Other, ShoppingListRole.Editor, Now);

        list.Duplicate(Other, Now).Members.ShouldBeEmpty();
    }
}
