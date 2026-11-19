using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListReopen
{
    [Fact]
    public void ReversesTheCompletion()
    {
        var list = Completed(out var bought, out var notBought);

        list.Reopen(Now).IsSuccess.ShouldBeTrue();

        list.Status.ShouldBe(ShoppingListStatus.Active);
        list.ShoppedOn.ShouldBeNull();
        list.CompletedAtUtc.ShouldBeNull();
        bought.State.ShouldBe(ShoppingListItemState.InCart);
        notBought.State.ShouldBe(ShoppingListItemState.ToBuy);
    }

    [Fact]
    public void RefusesAnActiveList()
    {
        Active().Reopen(Now).Status.ShouldBe(ResultStatus.Conflict);
    }
}
