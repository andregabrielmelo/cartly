using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// A list with its items and totals, as one of its readers sees it: <paramref name="YourRole"/>
/// is the caller's, and <paramref name="People"/> the owner and members with their names.
/// </summary>
public sealed record ShoppingListDto(
    ShoppingListId Id,
    UserId OwnerId,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint Version,
    ShoppingListTotals Totals,
    IReadOnlyList<ShoppingListItemDto> Items,
    ShoppingListRole YourRole,
    IReadOnlyList<ShoppingListPersonDto> People
)
{
    public static ShoppingListDto From(
        ShoppingList list,
        ShoppingListRole yourRole,
        IReadOnlyList<ShoppingListPersonDto> people
    ) =>
        new(
            list.Id,
            list.OwnerId,
            list.Name,
            list.Store,
            list.Currency,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.Version,
            list.Totals,
            [.. list.Items.OrderBy(item => item.Position).Select(ShoppingListItemDto.From)],
            yourRole,
            people
        );
}

public sealed record ShoppingListPersonDto(UserId UserId, UserName Name, ShoppingListRole Role);

public sealed record ShoppingListItemDto(
    ShoppingListItemId Id,
    ShoppingListItemName Name,
    ShoppingListItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    decimal? LineTotal,
    bool IsChecked,
    UserId AddedBy,
    DateTimeOffset AddedAtUtc,
    UserId? CheckedBy,
    DateTimeOffset? CheckedAtUtc
)
{
    public static ShoppingListItemDto From(ShoppingListItem item) =>
        new(
            item.Id,
            item.Name,
            item.Note,
            item.Quantity?.Value,
            item.Quantity?.Unit,
            item.Price?.Amount.Amount,
            item.Price?.Basis,
            item.LineTotal,
            item.IsChecked,
            item.AddedBy,
            item.AddedAtUtc,
            item.CheckedBy,
            item.CheckedAtUtc
        );
}

/// <summary>A list on the lists page, with its totals but not its items.</summary>
public sealed record ShoppingListSummaryDto(
    ShoppingListId Id,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    DateTimeOffset UpdatedAtUtc,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal Total,
    decimal CartTotal,
    ShoppingListRole YourRole,
    UserName OwnerName
);
