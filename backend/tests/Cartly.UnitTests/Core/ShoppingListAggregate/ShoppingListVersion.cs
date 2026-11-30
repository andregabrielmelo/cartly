using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

/// <summary>
/// The list's version (<c>IOptimisticLock</c>, ADR 024): every method that changes the aggregate,
/// even one item, calls <c>IncreaseVersion()</c>, so EF Core's check on the list's row catches a
/// race on any part of it, and an idempotent repeat leaves it alone. A new method that changes the
/// list needs a test here.
/// </summary>
public class ShoppingListVersion
{
    [Fact]
    public void StartsAtOne()
    {
        New().Version.ShouldBe(1);
    }

    [Fact]
    public void IncreasesWhenRenamedAndOnlyWhenTheNameChanges()
    {
        var list = New();

        list.Rename(ShoppingListName.From("Party"));
        list.Version.ShouldBe(2);

        list.Rename(ShoppingListName.From("Party"));
        list.Version.ShouldBe(2);
    }

    [Fact]
    public void IncreasesWhenTheStoreChangesAndOnlyThen()
    {
        var list = New();

        list.SetStore(null);
        list.Version.ShouldBe(2);

        list.SetStore(null);
        list.Version.ShouldBe(2);
    }

    [Fact]
    public void IncreasesWhenAnItemIsAddedButNotWhenTheSameIdIsAddedAgain()
    {
        var list = New();
        var item = Add(list);
        list.Version.ShouldBe(2);

        Add(list, id: item.Id);

        list.Version.ShouldBe(2);
    }

    [Fact]
    public void IncreasesWhenAnItemChangesButNotWhenTheChangeIsTheSame()
    {
        var list = New();
        var item = Add(list, "Milk");
        var before = list.Version;

        list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges { Name = ShoppingListItemName.From("Oat milk") }
            )
            .IsSuccess.ShouldBeTrue();
        list.Version.ShouldBe(before + 1);

        list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges { Name = ShoppingListItemName.From("Oat milk") }
            )
            .IsSuccess.ShouldBeTrue();
        list.Version.ShouldBe(before + 1);
    }

    [Fact]
    public void IncreasesWhenAnItemIsCheckedOrUncheckedButNotWhenRepeated()
    {
        var list = New();
        var item = Add(list);
        var before = list.Version;

        list.SetItemChecked(item.Id, true, Owner, Now);
        list.SetItemChecked(item.Id, true, Other, Now.AddMinutes(1));
        list.Version.ShouldBe(before + 1);

        list.SetItemChecked(item.Id, false, Owner, Now);
        list.SetItemChecked(item.Id, false, Owner, Now);
        list.Version.ShouldBe(before + 2);
    }

    [Fact]
    public void IncreasesWhenAnItemIsRemovedButNotWhenItIsAlreadyGone()
    {
        var list = New();
        var item = Add(list);
        var before = list.Version;

        list.RemoveItem(item.Id);
        list.RemoveItem(item.Id);

        list.Version.ShouldBe(before + 1);
    }

    [Fact]
    public void IncreasesWhenSomeoneJoinsOrLeavesButNotWhenRepeated()
    {
        var list = New();

        list.AddMember(Other, Now);
        list.AddMember(Other, Now);
        list.AddMember(Owner, Now);
        list.Version.ShouldBe(2);

        list.RemoveMember(Other);
        list.RemoveMember(Other);
        list.Version.ShouldBe(3);
    }

    [Fact]
    public void StaysTheSameWhenAChangeIsRefused()
    {
        var list = New();

        list.RemoveMember(Owner).IsSuccess.ShouldBeFalse();
        list.UpdateItem(ShoppingListItemId.New(), new ShoppingListItemChanges())
            .IsSuccess.ShouldBeFalse();
        list.SetItemChecked(ShoppingListItemId.New(), true, Owner, Now).IsSuccess.ShouldBeFalse();

        list.Version.ShouldBe(1);
    }
}
