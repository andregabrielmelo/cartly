using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListRemoveItem
{
    [Fact]
    public void RemovesTheItem()
    {
        var list = Active();
        var item = Add(list);

        list.RemoveItem(item.Id).IsSuccess.ShouldBeTrue();

        list.Items.ShouldBeEmpty();
    }

    [Fact]
    public void SucceedsForAnItemAlreadyGone()
    {
        Active().RemoveItem(ShoppingListItemId.New()).IsSuccess.ShouldBeTrue();
    }
}
