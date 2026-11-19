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
    decimal? Budget,
    ShoppingListStatus Status,
    ShoppingListStatus? ArchivedFrom,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateOnly? ShoppedOn,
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
            list.BudgetAmount,
            list.Status,
            list.ArchivedFrom,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.CompletedAtUtc,
            list.ShoppedOn,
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
    ShoppingListItemCategory Category,
    ShoppingListItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    decimal? LineTotal,
    decimal? PricePerBaseUnit,
    ShoppingListItemState State,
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
    ShoppingListStatus Status,
    DateTimeOffset UpdatedAtUtc,
    DateOnly? ShoppedOn,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal PlannedTotal,
    decimal CartTotal,
    BudgetStatus BudgetStatus,
    ShoppingListRole YourRole,
    UserName OwnerName
);
