using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListSetItemChecked
{
    [Fact]
    public void PutsTheItemInTheCartAndRecordsWho()
    {
        var list = Active();
        var item = Add(list);

        list.SetItemChecked(item.Id, true, Other, Now);

        item.State.ShouldBe(ShoppingListItemState.InCart);
        item.CheckedBy.ShouldBe(Other);
        item.CheckedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void IsAbsoluteSoCheckingTwiceKeepsItChecked()
    {
        var list = Active();
        var item = Add(list);

        list.SetItemChecked(item.Id, true, Owner, Now);
        list.SetItemChecked(item.Id, true, Other, Now.AddMinutes(1));

        item.State.ShouldBe(ShoppingListItemState.InCart);
        item.CheckedBy.ShouldBe(Owner);
    }

    [Fact]
    public void UncheckingClearsWhoChecked()
    {
        var list = Active();
        var item = Add(list);
        list.SetItemChecked(item.Id, true, Owner, Now);

        list.SetItemChecked(item.Id, false, Owner, Now);

        item.State.ShouldBe(ShoppingListItemState.ToBuy);
        item.CheckedBy.ShouldBeNull();
    }

    [Fact]
    public void CorrectsWhatWasBoughtOnACompletedList()
    {
        var list = Completed(out var bought, out var notBought);

        list.SetItemChecked(notBought.Id, true, Owner, Now);
        list.SetItemChecked(bought.Id, false, Owner, Now);

        notBought.State.ShouldBe(ShoppingListItemState.Purchased);
        bought.State.ShouldBe(ShoppingListItemState.NotPurchased);
    }

    [Fact]
    public void IsNotFoundForAnItemNotOnTheList()
    {
        Active()
            .SetItemChecked(ShoppingListItemId.New(), true, Owner, Now)
            .Status.ShouldBe(ResultStatus.NotFound);
    }
}
