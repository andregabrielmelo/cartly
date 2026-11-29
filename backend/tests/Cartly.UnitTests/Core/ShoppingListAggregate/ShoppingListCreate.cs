using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListCreate
{
    [Fact]
    public void StartsActiveForItsOwner()
    {
        var list = Active();

        list.Status.ShouldBe(ListStatus.Active);
        list.IsOwnedBy(Owner).ShouldBeTrue();
        list.IsOwnedBy(Other).ShouldBeFalse();
        list.CreatedAtUtc.ShouldBe(Now);
    }

    [Fact]
    public void RejectsABudgetOfZero()
    {
        ShoppingList
            .Create(Owner, ShoppingListName.From("Groceries"), Currency.BRL, null, 0m, Now)
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void RejectsABudgetWithTooManyDecimals()
    {
        ShoppingList
            .Create(Owner, ShoppingListName.From("Groceries"), Currency.BRL, null, 10.001m, Now)
            .Status.ShouldBe(ResultStatus.Invalid);
    }
}
