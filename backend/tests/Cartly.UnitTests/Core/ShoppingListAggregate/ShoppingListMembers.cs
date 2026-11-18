using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListMembers
{
    [Fact]
    public void GivesTheOwnerAndMembersTheirRoles()
    {
        var list = Active();

        list.AddMember(Other, ListRole.Editor, Now);

        list.RoleOf(Owner).ShouldBe(ListRole.Owner);
        list.RoleOf(Other).ShouldBe(ListRole.Editor);
        list.RoleOf(UserId.From(99)).ShouldBeNull();
        list.RoleOf(null).ShouldBeNull();
    }

    [Fact]
    public void KeepsAnExistingRoleWhenAddedAgain()
    {
        var list = Active();
        list.AddMember(Other, ListRole.Viewer, Now);

        list.AddMember(Other, ListRole.Editor, Now).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBe(ListRole.Viewer);
        list.Members.Count.ShouldBe(1);
    }

    [Fact]
    public void NeverMakesTheOwnerAMember()
    {
        var list = Active();

        list.AddMember(Owner, ListRole.Viewer, Now);

        list.Members.ShouldBeEmpty();
        list.RoleOf(Owner).ShouldBe(ListRole.Owner);
    }

    [Fact]
    public void ChangesAMembersRole()
    {
        var list = Active();
        list.AddMember(Other, ListRole.Viewer, Now);

        list.ChangeMemberRole(Other, ListRole.Editor, Now).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBe(ListRole.Editor);
    }

    [Fact]
    public void RefusesToMakeAMemberTheOwner()
    {
        var list = Active();
        list.AddMember(Other, ListRole.Viewer, Now);

        list.ChangeMemberRole(Other, ListRole.Owner, Now).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RemovesAMemberAndSucceedsAgainOnceTheyreGone()
    {
        var list = Active();
        list.AddMember(Other, ListRole.Editor, Now);

        list.RemoveMember(Other, Now).IsSuccess.ShouldBeTrue();
        list.RemoveMember(Other, Now).IsSuccess.ShouldBeTrue();

        list.RoleOf(Other).ShouldBeNull();
    }

    [Fact]
    public void KeepsTheOwner()
    {
        Active().RemoveMember(Owner, Now).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void LeavesMembersOutOfACopy()
    {
        var list = Active();
        list.AddMember(Other, ListRole.Editor, Now);

        list.Duplicate(Other, Now).Members.ShouldBeEmpty();
    }
}
