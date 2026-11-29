using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// An item's <see cref="Quantity"/> and unit price are stored whole, as optional complex
/// types in the item's row, and come back as the same value objects.
/// </summary>
public class ShoppingListItemStorage(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RoundTripsAQuantityAndAUnitPrice()
    {
        var quantity = Quantity.Create(1.5m, MeasurementUnit.Kilogram).Value;
        var price = Money.Create(12.99m, Currency.BRL).Value;

        var listId = await SavedListWithItemAsync(quantity, price);

        var item = (await ReloadAsync(listId)).Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBe(quantity);
        item.UnitPrice.ShouldBe(price);
        item.UnitPrice!.Currency.ShouldBe(Currency.BRL);
        item.LineTotalAmount.ShouldBe(19.49m);
        item.LineTotal.ShouldBe(Money.Create(19.49m, Currency.BRL).Value);
    }

    [Fact]
    public async Task RoundTripsAnItemWithNeither()
    {
        var listId = await SavedListWithItemAsync(null, null);

        var item = (await ReloadAsync(listId)).Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBeNull();
        item.UnitPrice.ShouldBeNull();
        item.LineTotal.ShouldBeNull();
        item.LineTotalAmount.ShouldBeNull();
    }

    [Fact]
    public async Task KeepsAStoredPriceWhenTheListIsSavedAgain()
    {
        var price = Money.Create(4.50m, Currency.BRL).Value;
        var listId = await SavedListWithItemAsync(null, price);

        using (var scope = NewScope())
        {
            var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
            var list = await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(listId),
                CancellationToken
            );
            list!
                .AddItem(
                    ShoppingListItemId.New(),
                    ShoppingListItemName.From("Eggs"),
                    null,
                    null,
                    Money.Create(12m, Currency.BRL).Value,
                    list.OwnerId,
                    DateTimeOffset.UtcNow
                )
                .IsSuccess.ShouldBeTrue();
            await lists.SaveChangesAsync(CancellationToken);
        }

        var reloaded = await ReloadAsync(listId);
        reloaded
            .Items.Select(item => item.UnitPrice!.Amount)
            .ShouldBe([4.50m, 12m], ignoreOrder: true);
    }

    private async Task<ShoppingListId> SavedListWithItemAsync(Quantity? quantity, Money? price)
    {
        var owner = NewUser();
        await GetRepository<User>().AddAsync(owner, CancellationToken);
        var list = ShoppingList.Create(
            owner.Id,
            ShoppingListName.From("Groceries"),
            Currency.BRL,
            null
        );
        list.AddItem(
                ShoppingListItemId.New(),
                ShoppingListItemName.From("Apples"),
                null,
                quantity,
                price,
                owner.Id,
                DateTimeOffset.UtcNow
            )
            .IsSuccess.ShouldBeTrue();
        await GetRepository<ShoppingList>().AddAsync(list, CancellationToken);
        return list.Id;
    }

    private async Task<ShoppingList> ReloadAsync(ShoppingListId id)
    {
        using var scope = NewScope();
        var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
        var list = await lists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(id),
            CancellationToken
        );
        return list.ShouldNotBeNull();
    }
}
