using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListCreate
{
    [Fact]
    public void CreatesAnEmptyListOwnedByTheCaller()
    {
        var list = New();

        list.OwnerId.ShouldBe(Owner);
        list.Name.Value.ShouldBe("Groceries");
        list.Store!.Value.Value.ShouldBe("Market");
        list.Currency.ShouldBe(Currency.BRL);
        list.Items.ShouldBeEmpty();
        list.RoleOf(Owner).ShouldBe(ShoppingListRole.Owner);
    }

    [Fact]
    public void RenamesAndChangesTheStore()
    {
        var list = New();

        list.Rename(ShoppingListName.From("Party"));
        list.SetStore(null);

        list.Name.Value.ShouldBe("Party");
        list.Store.ShouldBeNull();
    }
}
