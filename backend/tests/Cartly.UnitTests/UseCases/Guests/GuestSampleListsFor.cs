using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Guests.Create;

namespace Cartly.UnitTests.UseCases.Guests;

/// <summary><see cref="GuestSampleLists.For"/>: lists that show what Cartly does.</summary>
public class GuestSampleListsFor
{
    private static readonly UserId Guest = UserId.From(7);
    private static readonly UserId Friend = UserId.From(8);

    private static readonly IReadOnlyList<ShoppingList> Lists = GuestSampleLists.For(
        Guest,
        Friend,
        DateTimeOffset.UnixEpoch
    );

    [Fact]
    public void GivesTheGuestOneListTheyOwnAndOneSharedWithThem() =>
        Lists
            .Select(list => list.RoleOf(Guest))
            .ShouldBe([ShoppingListRole.Owner, ShoppingListRole.Member]);

    [Fact]
    public void PutsPartOfTheGuestsListInTheCartWithTotals()
    {
        var groceries = Lists[0];

        groceries.Totals.Total.ShouldBe(Money.Create(156.26m, Currency.BRL));
        groceries.Totals.CartTotal.ShouldBe(Money.Create(41.06m, Currency.BRL));
        groceries.Totals.PricedItemCount.ShouldBe(8);
        groceries.Totals.ItemCount.ShouldBe(9);
    }

    [Fact]
    public void UsesEveryKindOfUnit() =>
        Lists
            .SelectMany(list => list.Items)
            .Select(item => item.Quantity?.Unit.BaseUnit)
            .OfType<MeasurementUnit>()
            .Distinct()
            .Count()
            .ShouldBe(4);

    [Fact]
    public void HasItemsTheFriendPutInTheCart() =>
        Lists[0].Items.ShouldContain(item => item.IsChecked && item.CheckedBy == Friend);
}
