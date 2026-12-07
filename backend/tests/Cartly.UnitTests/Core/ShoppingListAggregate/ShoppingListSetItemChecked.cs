using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListSetItemChecked
{
    [Fact]
    public void PutsAnItemInTheCartAndRemembersWho()
    {
        var list = New();
        var item = Add(list);

        list.SetItemChecked(item.Id, true, Other, Now);

        item.IsChecked.ShouldBeTrue();
        item.CheckedBy.ShouldBe(Other);
        item.CheckedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void KeepsWhoCheckedItFirstWhenCheckedAgain()
    {
        var list = New();
        var item = Add(list);
        list.SetItemChecked(item.Id, true, Other, Now);

        list.SetItemChecked(item.Id, true, Owner, Now.AddMinutes(1));

        item.CheckedBy.ShouldBe(Other);
        item.CheckedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void TakesAnItemOutOfTheCart()
    {
        var list = New();
        var item = Add(list);
        list.SetItemChecked(item.Id, true, Owner, Now);

        list.SetItemChecked(item.Id, false, Owner, Now);

        item.IsChecked.ShouldBeFalse();
        item.CheckedBy.ShouldBeNull();
        item.CheckedAtUtc.ShouldBeNull();
    }

    [Fact]
    public void ThrowsForAnUnknownItem()
    {
        Should.Throw<ShoppingListItemNotFoundException>(() =>
            New().SetItemChecked(ShoppingListItemId.New(), true, Owner, Now)
        );
    }
}
