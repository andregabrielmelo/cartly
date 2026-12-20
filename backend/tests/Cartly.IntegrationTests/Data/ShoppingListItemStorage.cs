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
        var quantity = Quantity.Create(1.5m, MeasurementUnit.Kilogram);
        var price = Money.Create(12.99m, Currency.BRL);

        var listId = await SavedListWithItemAsync(quantity, price);

        var item = (await ReloadAsync(listId)).Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBe(quantity);
        item.UnitPrice.ShouldBe(price);
        item.UnitPrice!.Currency.ShouldBe(Currency.BRL);
        item.LineTotalAmount.ShouldBe(19.49m);
        item.LineTotal.ShouldBe(Money.Create(19.49m, Currency.BRL));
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
        var price = Money.Create(4.50m, Currency.BRL);
        var listId = await SavedListWithItemAsync(null, price);

        using (var scope = NewScope())
        {
            var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
            var list = await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(listId),
                CancellationToken
            );
            list!.AddItem(
                ShoppingListItemId.New(),
                ShoppingListItemName.From("Eggs"),
                null,
                null,
                Money.Create(12m, Currency.BRL),
                list.OwnerId,
                DateTimeOffset.UtcNow
            );
            await lists.SaveChangesAsync(CancellationToken);
        }

        var reloaded = await ReloadAsync(listId);
        reloaded
            .Items.Select(item => item.UnitPrice!.Amount)
            .ShouldBe([4.50m, 12m], ignoreOrder: true);
    }

    [Fact]
    public async Task RefusesAStoredQuantityThatBreaksItsRules()
    {
        // EF Core builds the stored value with the value object's own constructor (ADR 045).
        var listId = await SavedListWithItemAsync(Quantity.Create(1m, MeasurementUnit.Piece), null);
        await DbContext.Database.ExecuteSqlAsync(
            $"UPDATE shopping_list_items SET quantity_value = 1.5 WHERE shopping_list_id = {listId.Value}",
            CancellationToken
        );

        var exception = await Should.ThrowAsync<ArgumentException>(() => ReloadAsync(listId));

        exception.Message.ShouldContain("must be a whole number");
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
        );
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
