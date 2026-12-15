using Ardalis.Specification;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.ShoppingListItems.Add;
using Cartly.UseCases.ShoppingLists;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.UseCases.ShoppingListItems;

public class AddShoppingListItemHandlerHandle
{
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ShoppingList _list = New();

    public AddShoppingListItemHandlerHandle()
    {
        _currentUser.Id.Returns(Owner);
        _lists
            .FirstOrDefaultAsync(
                Arg.Any<ISingleResultSpecification<ShoppingList>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_list);
    }

    private Task<Result<ShoppingListDto>> Send(ShoppingListItemId? itemId) =>
        new AddShoppingListItemHandler(_lists, _currentUser, TimeProvider.System)
            .Handle(
                new AddShoppingListItemCommand(
                    _list.Id,
                    itemId,
                    ShoppingListItemName.From("Milk"),
                    null,
                    null,
                    null,
                    null
                ),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    private void IdIsUsedElsewhere(bool used) =>
        _lists
            .AnyAsync(Arg.Any<ISpecification<ShoppingList>>(), Arg.Any<CancellationToken>())
            .Returns(used);

    [Fact]
    public async Task RefusesAnItemIdAnotherListUses()
    {
        IdIsUsedElsewhere(true);

        var result = await Send(ShoppingListItemId.New());

        result.ShouldFailWith(ShoppingListErrors.ItemIdTaken);
        _list.Items.ShouldBeEmpty();
        await _lists.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddsAnItemWithANewClientId()
    {
        IdIsUsedElsewhere(false);
        var itemId = ShoppingListItemId.New();

        var result = await Send(itemId);

        result.ShouldSucceed().Items.ShouldHaveSingleItem().Id.ShouldBe(itemId);
    }

    [Fact]
    public async Task RepeatsAnAddOnThisListWithoutLookingTheIdUp()
    {
        var itemId = Add(_list, id: ShoppingListItemId.New()).Id;

        var result = await Send(itemId);

        result.ShouldSucceed().Items.ShouldHaveSingleItem().Id.ShouldBe(itemId);
        await _lists
            .DidNotReceive()
            .AnyAsync(Arg.Any<ISpecification<ShoppingList>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DoesNotLookUpAnIdItMakesItself()
    {
        var result = await Send(null);

        result.ShouldSucceed().Items.ShouldHaveSingleItem();
        await _lists
            .DidNotReceive()
            .AnyAsync(Arg.Any<ISpecification<ShoppingList>>(), Arg.Any<CancellationToken>());
    }
}
