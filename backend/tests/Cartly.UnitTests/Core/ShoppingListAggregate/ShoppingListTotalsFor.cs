using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListTotalsFor
{
    [Fact]
    public void AddsTheRoundedLineTotalsAndCountsThePricedItems()
    {
        var list = Active();
        Add(list, "Apples", price: 9.99m, quantity: 1.255m, unit: MeasurementUnit.Kilogram);
        Add(list, "Milk", price: 4.50m, quantity: 2m);
        Add(list, "Salt");

        var totals = list.Totals;

        totals.PlannedTotal.Amount.ShouldBe(12.54m + 9.00m);
        totals.ItemCount.ShouldBe(3);
        totals.PricedItemCount.ShouldBe(2);
    }

    [Fact]
    public void CountsOnlyCheckedItemsInTheCart()
    {
        var list = Active();
        var milk = Add(list, "Milk", price: 4.50m);
        Add(list, "Bread", price: 8m);

        list.SetItemChecked(milk.Id, true, Owner, Now);

        list.Totals.CartTotal.Amount.ShouldBe(4.50m);
    }

    [Fact]
    public void LeavesItemsNotBoughtOutOfThePlannedTotal()
    {
        var list = Completed(out _, out _);

        list.Totals.PlannedTotal.Amount.ShouldBe(8.50m);
        list.Totals.ItemCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(null, "NoBudget")]
    [InlineData("100", "Under")]
    [InlineData("20", "Near")]
    [InlineData("10", "Over")]
    public void ComparesThePlannedTotalWithTheBudget(string? budget, string expected)
    {
        var list = Active(
            budget: budget is null
                ? null
                : decimal.Parse(budget, System.Globalization.CultureInfo.InvariantCulture)
        );
        Add(list, "Cheese", price: 19m);

        list.Totals.BudgetStatus.ToString().ShouldBe(expected);
    }

    [Fact]
    public void IsUnknownWithABudgetButNoPrices()
    {
        var list = Active(budget: 50m);
        Add(list, "Salt");

        list.Totals.BudgetStatus.ShouldBe(BudgetStatus.Unknown);
    }
}
