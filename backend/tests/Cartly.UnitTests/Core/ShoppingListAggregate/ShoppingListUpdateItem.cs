using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListUpdateItem
{
    private static Price Price(decimal amount, Currency? currency = null) =>
        new(Money.Create(amount, currency ?? Currency.BRL).Value, PriceBasis.PerUnit);

    [Fact]
    public void ChangesOnlyTheFieldsGiven()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges { Name = ShoppingListItemName.From("Oat milk") }
            )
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
        list.UpdateItem(
            item.Id,
            new ShoppingListItemChanges { Note = ShoppingListItemNote.From("Lactose free") }
        );

        list.UpdateItem(item.Id, new ShoppingListItemChanges()).IsSuccess.ShouldBeTrue();

        item.Name.Value.ShouldBe("Milk");
        item.Note.ShouldBe(ShoppingListItemNote.From("Lactose free"));
        item.LineTotal.ShouldBe(9.00m);
    }

    [Fact]
    public void RecomputesTheLineTotalWhenTheQuantityChanges()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(
            item.Id,
            new ShoppingListItemChanges
            {
                Quantity = Quantity.Create(3m, MeasurementUnit.Piece).Value,
            }
        );

        item.LineTotal.ShouldBe(13.50m);
    }

    [Fact]
    public void RemovesTheNoteGivenNull()
    {
        var list = Active();
        var item = Add(list);
        list.UpdateItem(
            item.Id,
            new ShoppingListItemChanges { Note = ShoppingListItemNote.From("Lactose free") }
        );

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Note = null });

        item.Note.ShouldBeNull();
    }

    [Fact]
    public void RemovesThePriceGivenNull()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Price = null });

        item.HasPrice.ShouldBeFalse();
        item.LineTotal.ShouldBeNull();
    }

    [Fact]
    public void RemovesTheQuantityGivenNullAndCountsTheLineAsOne()
    {
        var list = Active();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Quantity = null });

        item.QuantityValue.ShouldBeNull();
        item.LineTotal.ShouldBe(4.50m);
    }

    [Fact]
    public void ThrowsForAPriceInAnotherCurrency()
    {
        var list = Active(Currency.BRL);
        var item = Add(list);

        Should.Throw<InvalidOperationException>(() =>
            list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges { Price = Price(1m, Currency.USD) }
            )
        );
    }

    [Fact]
    public void TakesPriceCorrectionsOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ShoppingListItemChanges { Price = Price(9m) })
            .IsSuccess.ShouldBeTrue();

        bought.PriceAmount.ShouldBe(9m);
        list.Totals.PlannedTotal.Amount.ShouldBe(9m);
    }

    [Fact]
    public void RefusesRenamingOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(
                bought.Id,
                new ShoppingListItemChanges { Name = ShoppingListItemName.From("Rye") }
            )
            .Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void RefusesRemovingTheNoteOnACompletedList()
    {
        var list = Completed(out var bought, out _);

        list.UpdateItem(bought.Id, new ShoppingListItemChanges { Note = null })
            .Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void IsNotFoundForAnItemNotOnTheList()
    {
        var list = Active();

        list.UpdateItem(ShoppingListItemId.New(), new ShoppingListItemChanges())
            .Status.ShouldBe(ResultStatus.NotFound);
    }
}
