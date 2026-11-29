using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListMoveItem
{
    private static List<string> Order(ShoppingList list) =>
        [.. list.Items.OrderBy(item => item.Position).Select(item => item.Name.Value)];

    [Fact]
    public void MovesAnItemBetweenTwoOthers()
    {
        var list = Active();
        var a = Add(list, "A");
        Add(list, "B");
        var c = Add(list, "C");

        list.MoveItem(c.Id, a.Id, Now).IsSuccess.ShouldBeTrue();

        Order(list).ShouldBe(["A", "C", "B"]);
    }

    [Fact]
    public void MovesAnItemToTheTop()
    {
        var list = Active();
        Add(list, "A");
        var b = Add(list, "B");

        list.MoveItem(b.Id, null, Now);

        Order(list).ShouldBe(["B", "A"]);
    }

    [Fact]
    public void RenumbersWhenTheGapGetsTooSmall()
    {
        var list = Active();
        var a = Add(list, "A");
        var b = Add(list, "B");
        var c = Add(list, "C");

        // Each move halves the gap after A, until it's below the minimum and the list is renumbered.
        for (var i = 0; i < 40; i++)
        {
            var mover = i % 2 == 0 ? c : b;
            list.MoveItem(mover.Id, a.Id, Now).IsSuccess.ShouldBeTrue();
        }

        list.Items.Select(item => item.Position).Distinct().Count().ShouldBe(3);
        Order(list)[0].ShouldBe("A");
    }

    [Fact]
    public void IsNotFoundForAnUnknownNeighbor()
    {
        var list = Active();
        var a = Add(list, "A");

        list.MoveItem(a.Id, ShoppingListItemId.New(), Now).Status.ShouldBe(ResultStatus.NotFound);
    }
}
