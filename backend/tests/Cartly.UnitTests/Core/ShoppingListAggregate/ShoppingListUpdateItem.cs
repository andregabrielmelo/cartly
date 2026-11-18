using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListUpdateItem
{
    [Fact]
    public void ChangesOnlyTheFieldsSent()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(item.Id, new ItemChanges { Name = ItemName.From("Oat milk") }, Now)
            .IsSuccess.ShouldBeTrue();

        item.Name.Value.ShouldBe("Oat milk");
        item.PriceAmount.ShouldBe(4.50m);
        item.QuantityValue.ShouldBe(2m);
    }

    [Fact]
    public void RecomputesTheLineTotalWhenTheQuantityChanges()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(
            item.Id,
            new ItemChanges { Quantity = Quantity.Create(3m, MeasurementUnit.Piece).Value },
            Now
        );

        item.LineTotal.ShouldBe(13.50m);
    }

    [Fact]
    public void ClearsThePrice()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m);

        list.UpdateItem(item.Id, new ItemChanges { ClearPrice = true }, Now);

        item.HasPrice.ShouldBeFalse();
        item.LineTotal.ShouldBeNull();
    }

    [Fact]
    public void RejectsAPriceWithTooManyDecimals()
    {
        var list = Active();
        var item = Add(list, "Milk");

        list.UpdateItem(item.Id, new ItemChanges { PriceAmount = 1.234m }, Now)
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void TakesPriceCorrectionsOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ItemChanges { PriceAmount = 9m }, Now)
            .IsSuccess.ShouldBeTrue();

        bought.PriceAmount.ShouldBe(9m);
        list.Totals.PlannedTotal.Amount.ShouldBe(9m);
    }

    [Fact]
    public void RefusesRenamingOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ItemChanges { Name = ItemName.From("Rye") }, Now)
            .Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void IsNotFoundForAnItemNotOnTheList()
    {
        var list = Active();

        list.UpdateItem(ShoppingListItemId.New(), new ItemChanges(), Now)
            .Status.ShouldBe(ResultStatus.NotFound);
    }
}
