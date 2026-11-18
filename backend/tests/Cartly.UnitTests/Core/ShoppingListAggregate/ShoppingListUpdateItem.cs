using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListUpdateItem
{
    private static ItemPrice Price(decimal amount, Currency? currency = null) =>
        new(Money.Create(amount, currency ?? Currency.BRL).Value, PriceBasis.PerUnit);

    [Fact]
    public void ChangesOnlyTheFieldsGiven()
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
    public void KeepsEverythingGivenNoChanges()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);
        list.UpdateItem(item.Id, new ItemChanges { Note = ItemNote.From("Lactose free") }, Now);

        list.UpdateItem(item.Id, new ItemChanges(), Now).IsSuccess.ShouldBeTrue();

        item.Name.Value.ShouldBe("Milk");
        item.Note.ShouldBe(ItemNote.From("Lactose free"));
        item.LineTotal.ShouldBe(9.00m);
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
    public void RemovesTheNoteGivenNull()
    {
        var list = Active();
        var item = Add(list);
        list.UpdateItem(item.Id, new ItemChanges { Note = ItemNote.From("Lactose free") }, Now);

        list.UpdateItem(item.Id, new ItemChanges { Note = null }, Now);

        item.Note.ShouldBeNull();
    }

    [Fact]
    public void RemovesThePriceGivenNull()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m);

        list.UpdateItem(item.Id, new ItemChanges { Price = null }, Now);

        item.HasPrice.ShouldBeFalse();
        item.LineTotal.ShouldBeNull();
    }

    [Fact]
    public void RemovesTheQuantityGivenNullAndCountsTheLineAsOne()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(item.Id, new ItemChanges { Quantity = null }, Now);

        item.QuantityValue.ShouldBeNull();
        item.LineTotal.ShouldBe(4.50m);
    }

    [Fact]
    public void ThrowsForAPriceInAnotherCurrency()
    {
        var list = Active(Currency.BRL);
        var item = Add(list);

        Should.Throw<InvalidOperationException>(() =>
            list.UpdateItem(item.Id, new ItemChanges { Price = Price(1m, Currency.USD) }, Now)
        );
    }

    [Fact]
    public void TakesPriceCorrectionsOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ItemChanges { Price = Price(9m) }, Now)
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
    public void RefusesRemovingTheNoteOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ItemChanges { Note = null }, Now)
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
