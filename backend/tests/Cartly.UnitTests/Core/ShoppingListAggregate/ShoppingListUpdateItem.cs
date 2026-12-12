using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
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
        );

        item.Name.Value.ShouldBe("Oat milk");
        item.UnitPrice!.Amount.ShouldBe(4.50m);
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

        list.UpdateItem(item.Id, new ShoppingListItemChanges());

        item.Name.Value.ShouldBe("Milk");
        item.Note.ShouldBe(ShoppingListItemNote.From("Lactose free"));
        item.LineTotal!.Amount.ShouldBe(9.00m);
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
                Quantity = Quantity.Create(3m, MeasurementUnit.Piece).ShouldSucceed(),
            }
        );

        item.LineTotal!.Amount.ShouldBe(13.50m);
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
    public void RemovesTheUnitPriceGivenNull()
    {
        var list = New();
        var item = Add(list, "Milk", price: 4.50m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { UnitPrice = null });

        item.UnitPrice.ShouldBeNull();
        item.LineTotal.ShouldBeNull();
    }

    [Fact]
    public void RemovesTheQuantityGivenNullAndCountsTheLineAsOne()
    {
        var list = New();
        var item = Add(list, "Milk", price: 4.50m, quantity: 2m);

        list.UpdateItem(item.Id, new ShoppingListItemChanges { Quantity = null });

        item.Quantity.ShouldBeNull();
        item.LineTotal!.Amount.ShouldBe(4.50m);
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
                    UnitPrice = Money.Create(1m, Currency.USD).ShouldSucceed(),
                }
            )
        );
    }

    [Fact]
    public void IsNotFoundForAnItemNotOnTheList()
    {
        var list = New();

        Should.Throw<ShoppingListItemNotFoundException>(() =>
            list.UpdateItem(ShoppingListItemId.New(), new ShoppingListItemChanges())
        );
    }
}
