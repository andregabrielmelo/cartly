using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListComplete
{
    [Fact]
    public void MarksCartItemsBoughtAndTheRestNotBought()
    {
        var list = Completed(out var bought, out var notBought);

        list.Status.ShouldBe(ShoppingListStatus.Completed);
        list.ShoppedOn.ShouldBe(Today);
        list.CompletedBy.ShouldBe(Owner);
        bought.State.ShouldBe(ShoppingListItemState.Purchased);
        notBought.State.ShouldBe(ShoppingListItemState.NotPurchased);
    }

    [Fact]
    public void NeedsAnItemInTheCart()
    {
        var list = Active();
        Add(list);

        list.Complete(Today, false, Owner, Now).Status.ShouldBe(ResultStatus.Conflict);
        list.Status.ShouldBe(ShoppingListStatus.Active);
    }

    [Fact]
    public void CarriesTheItemsNotBoughtOverToANewList()
    {
        var list = Active();
        var milk = Add(list, "Milk", price: 4.50m);
        Add(list, "Eggs", price: 12m, quantity: 2m);
        list.SetItemChecked(milk.Id, true, Owner, Now);

        var carried = list.Complete(Today, carryOver: true, Owner, Now).Value;

        carried.ShouldNotBeNull();
        carried.Id.ShouldNotBe(list.Id);
        carried.Status.ShouldBe(ShoppingListStatus.Active);
        var item = carried.Items.ShouldHaveSingleItem();
        item.Name.Value.ShouldBe("Eggs");
        item.State.ShouldBe(ShoppingListItemState.ToBuy);
        item.ShoppingListId.ShouldBe(carried.Id);
        item.LineTotal.ShouldBe(24m);
    }

    [Fact]
    public void CarriesNothingOverWhenEverythingWasBought()
    {
        var list = Active();
        var milk = Add(list);
        list.SetItemChecked(milk.Id, true, Owner, Now);

        list.Complete(Today, carryOver: true, Owner, Now).Value.ShouldBeNull();
    }
}
