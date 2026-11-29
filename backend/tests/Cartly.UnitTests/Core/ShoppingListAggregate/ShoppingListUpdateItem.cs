using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListUpdateItem
{
    [Fact]
    public void ChangesOnlyTheFieldsGiven()
    {
        var list = New();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges { Name = ShoppingListItemName.From("Oat milk") }
            )
            .IsSuccess.ShouldBeTrue();

        item.Name.Value.ShouldBe("Oat milk");
        item.Price!.Amount.Amount.ShouldBe(4.50m);
        item.Quantity!.Value.ShouldBe(2m);
    }

    [Fact]
    public void KeepsEverythingGivenNoChanges()
    {
        var list = New();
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
        var list = New();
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
        var list = New();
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
        var list = New();
        var item = Add(list, "Milk", price: 4.50m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Price = null });

        item.Price.ShouldBeNull();
        item.LineTotal.ShouldBeNull();
    }

    [Fact]
    public void RemovesTheQuantityGivenNullAndCountsTheLineAsOne()
    {
        var list = New();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Quantity = null });

        item.Quantity.ShouldBeNull();
        item.LineTotal.ShouldBe(4.50m);
    }

    [Fact]
    public void ThrowsForAPriceInAnotherCurrency()
    {
        var list = New();
        var item = Add(list);

        Should.Throw<InvalidOperationException>(() =>
            list.UpdateItem(
                item.Id,
                new ShoppingListItemChanges
                {
                    Price = new Price(Money.Create(1m, Currency.USD).Value, PriceBasis.PerUnit),
                }
            )
        );
    }

    [Fact]
    public void IsNotFoundForAnItemNotOnTheList()
    {
        var list = New();

        list.UpdateItem(ShoppingListItemId.New(), new ShoppingListItemChanges())
            .Status.ShouldBe(ResultStatus.NotFound);
    }
}
