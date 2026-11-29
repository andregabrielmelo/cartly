using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListAddItem
{
    [Fact]
    public void AddsItemsInOrderAtTheEnd()
    {
        var list = Active();

        var first = Add(list, "Milk");
        var second = Add(list, "Bread");

        second.Position.ShouldBeGreaterThan(first.Position);
        second.State.ShouldBe(ShoppingListItemState.ToBuy);
        second.AddedBy.ShouldBe(Owner);
    }

    [Fact]
    public void IsIdempotentOnTheItemId()
    {
        var list = Active();
        var id = ShoppingListItemId.New();

        var first = Add(list, "Milk", id: id);
        var again = Add(list, "Something else", id: id);

        again.ShouldBeSameAs(first);
        list.Items.Count.ShouldBe(1);
    }

    [Fact]
    public void NormalizesTheNameForMatching()
    {
        var list = Active();

        Add(list, "  Pão   de  Açúcar ").NormalizedName.ShouldBe("pao de acucar");
    }

    [Fact]
    public void StoresTheDerivedLineTotalAndPricePerBaseUnit()
    {
        var list = Active();

        var item = Add(
            list,
            "Ham",
            price: 39.90m,
            quantity: 200m,
            unit: MeasurementUnit.Gram,
            basis: PriceBasis.LineTotal
        );

        item.LineTotal.ShouldBe(39.90m);
        item.PricePerBaseUnit.ShouldBe(199.5m);
    }

    [Fact]
    public void RefusesOnACompletedList()
    {
        var list = Completed(out _, out _);

        list.AddItem(
                ShoppingListItemId.New(),
                ShoppingListItemName.From("Late"),
                ShoppingListItemCategory.Other,
                null,
                null,
                null,
                Owner,
                Now
            )
            .Status.ShouldBe(ResultStatus.Conflict);
    }
}
