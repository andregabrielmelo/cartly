using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListArchive
{
    [Fact]
    public void RestoresAnArchivedCompletedListToTheHistory()
    {
        var list = Completed(out _, out _);

        list.Archive(Now);
        list.Status.ShouldBe(ListStatus.Archived);
        list.Restore(Now);

        list.Status.ShouldBe(ListStatus.Completed);
        list.ArchivedFrom.ShouldBeNull();
    }

    [Fact]
    public void FreezesTheItemsWhileArchived()
    {
        var list = Active();
        var item = Add(list);
        list.Archive(Now);

        list.SetItemChecked(item.Id, true, Owner, Now).Status.ShouldBe(ResultStatus.Conflict);
        list.Rename(ShoppingListName.From("New"), Now).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void IsIdempotent()
    {
        var list = Active();

        list.Archive(Now);
        list.Archive(Now).IsSuccess.ShouldBeTrue();
        list.Restore(Now);

        list.Status.ShouldBe(ListStatus.Active);
    }
}
