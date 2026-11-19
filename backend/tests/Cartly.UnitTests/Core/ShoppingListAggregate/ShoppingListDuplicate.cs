using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListDuplicate
{
    [Fact]
    public void CopiesEveryItemToBuyAgainForTheNewOwner()
    {
        var list = Completed(out _, out _);

        var copy = list.Duplicate(Other, Now);

        copy.Id.ShouldNotBe(list.Id);
        copy.OwnerId.ShouldBe(Other);
        copy.Name.ShouldBe(list.Name);
        copy.Status.ShouldBe(ShoppingListStatus.Active);
        copy.Items.Count.ShouldBe(2);
        copy.Items.ShouldAllBe(item =>
            item.State == ShoppingListItemState.ToBuy && item.CheckedBy == null
        );
        copy.Totals.PlannedTotal.Amount.ShouldBe(20.50m);
    }
}
