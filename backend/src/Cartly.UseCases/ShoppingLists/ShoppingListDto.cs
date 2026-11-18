using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists;

/// <summary>A list with its items and totals, as its readers see it.</summary>
public sealed record ShoppingListDto(
    ShoppingListId Id,
    UserId OwnerId,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    decimal? Budget,
    ListStatus Status,
    ListStatus? ArchivedFrom,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateOnly? ShoppedOn,
    uint Version,
    ShoppingListTotals Totals,
    IReadOnlyList<ShoppingListItemDto> Items
)
{
    public static ShoppingListDto From(ShoppingList list) =>
        new(
            list.Id,
            list.OwnerId,
            list.Name,
            list.Store,
            list.Currency,
            list.BudgetAmount,
            list.Status,
            list.ArchivedFrom,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.CompletedAtUtc,
            list.ShoppedOn,
            list.Version,
            list.Totals,
            [.. list.Items.OrderBy(item => item.Position).Select(ShoppingListItemDto.From)]
        );
}

public sealed record ShoppingListItemDto(
    ShoppingListItemId Id,
    ItemName Name,
    ItemCategory Category,
    ItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    decimal? LineTotal,
    decimal? PricePerBaseUnit,
    ItemState State,
    double Position,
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
            item.Category,
            item.Note,
            item.QuantityValue,
            item.QuantityUnit,
            item.PriceAmount,
            item.PriceBasis,
            item.LineTotal,
            item.PricePerBaseUnit,
            item.State,
            item.Position,
            item.AddedBy,
            item.AddedAtUtc,
            item.CheckedBy,
            item.CheckedAtUtc
        );
}

/// <summary>A list in the lists page or the history, with its totals but not its items.</summary>
public sealed record ShoppingListSummaryDto(
    ShoppingListId Id,
    ShoppingListName Name,
    StoreName? Store,
    Currency Currency,
    decimal? Budget,
    ListStatus Status,
    DateTimeOffset UpdatedAtUtc,
    DateOnly? ShoppedOn,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal PlannedTotal,
    decimal CartTotal,
    BudgetStatus BudgetStatus
);
