using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListArchive
{
    [Fact]
    public void RestoresAnArchivedCompletedListToTheHistory()
    {
        var list = Completed(out _, out _);

        list.Archive();
        list.Status.ShouldBe(ShoppingListStatus.Archived);
        list.Restore();

        list.Status.ShouldBe(ShoppingListStatus.Completed);
        list.ArchivedFrom.ShouldBeNull();
    }

    [Fact]
    public void FreezesTheItemsWhileArchived()
    {
        var list = Active();
        var item = Add(list);
        list.Archive();

        list.SetItemChecked(item.Id, true, Owner, Now).Status.ShouldBe(ResultStatus.Conflict);
        list.Rename(ShoppingListName.From("New")).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void IsIdempotent()
    {
        var list = Active();

        list.Archive();
        list.Archive().IsSuccess.ShouldBeTrue();
        list.Restore();

        list.Status.ShouldBe(ShoppingListStatus.Active);
    }
}
