using Cartly.Core.Enumerations;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListTotalsFor
{
    [Fact]
    public void AddsUpEveryPricedItemAndTheCheckedOnes()
    {
        var list = New();
        var milk = Add(list, "Milk", price: 4.50m, quantity: 2m);
        Add(list, "Ham", price: 39.90m, quantity: 0.25m, unit: MeasurementUnit.Kilogram);
        Add(list, "Gift", price: 10m, basis: PriceBasis.LineTotal, quantity: 3m);
        Add(list, "Eggs");
        list.SetItemChecked(milk.Id, true, Owner, Now);

        var totals = list.Totals;

        totals.Total.Amount.ShouldBe(9m + 9.98m + 10m);
        totals.CartTotal.Amount.ShouldBe(9m);
        totals.ItemCount.ShouldBe(4);
        totals.PricedItemCount.ShouldBe(3);
    }

    [Fact]
    public void IsZeroForAnEmptyList()
    {
        var totals = New().Totals;

        totals.Total.Amount.ShouldBe(0m);
        totals.CartTotal.Amount.ShouldBe(0m);
        totals.ItemCount.ShouldBe(0);
        totals.PricedItemCount.ShouldBe(0);
    }
}
