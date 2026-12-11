using Ardalis.Specification;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.GetShoppingList;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.UseCases.ShoppingLists;

public class GetShoppingListHandlerHandle
{
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ShoppingList _list = New();

    public GetShoppingListHandlerHandle()
    {
        _list.AddMember(Other, Now);
        _currentUser.Id.Returns(Owner);
        _lists
            .FirstOrDefaultAsync(
                Arg.Any<ISingleResultSpecification<ShoppingList>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_list);
        _users
            .ListAsync(Arg.Any<UsersByIdsSpecification>(), Arg.Any<CancellationToken>())
            .Returns([TestUsers.Saved(Owner.Value), TestUsers.Saved(Other.Value)]);
    }

    private Task<Result<ShoppingListDto>> Get(ShoppingListExpansions expand) =>
        new GetShoppingListHandler(_lists, _users, _currentUser)
            .Handle(
                new GetShoppingListQuery(_list.Id, expand),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    [Fact]
    public async Task LoadsNoUsersWithoutExpansions()
    {
        var result = await Get(ShoppingListExpansions.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Owner.ShouldBeNull();
        result.Value.Members.ShouldHaveSingleItem().User.ShouldBeNull();
        await _users
            .DidNotReceiveWithAnyArgs()
            .ListAsync(Arg.Any<UsersByIdsSpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FillsInOnlyTheOwnerWhenItIsExpanded()
    {
        var result = await Get(ShoppingListExpansions.Owner);

        result.Value.Owner.ShouldNotBeNull().Id.ShouldBe(Owner);
        result.Value.Members.ShouldHaveSingleItem().User.ShouldBeNull();
    }

    [Fact]
    public async Task FillsInOnlyTheMembersWhenTheyAreExpanded()
    {
        var result = await Get(ShoppingListExpansions.Members);

        result.Value.Owner.ShouldBeNull();
        result.Value.Members.ShouldHaveSingleItem().User.ShouldNotBeNull().Id.ShouldBe(Other);
    }

    [Fact]
    public async Task FillsInBothWhenBothAreExpanded()
    {
        var result = await Get(ShoppingListExpansions.Owner | ShoppingListExpansions.Members);

        result.Value.Owner.ShouldNotBeNull();
        result.Value.Members.ShouldHaveSingleItem().User.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReturnsNotFoundToSomeoneNotOnTheList()
    {
        _currentUser.Id.Returns(UserId.From(99));

        (await Get(ShoppingListExpansions.Owner)).Status.ShouldBe(ResultStatus.NotFound);
    }
}
