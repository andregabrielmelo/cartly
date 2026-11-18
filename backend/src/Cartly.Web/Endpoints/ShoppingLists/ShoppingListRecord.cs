using Cartly.UseCases.ShoppingLists;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>A list with its items and totals. <c>version</c> is also sent as the <c>ETag</c> header.</summary>
public sealed record ShoppingListRecord(
    Guid Id,
    int OwnerId,
    string Name,
    string? Store,
    string Currency,
    decimal? Budget,
    string Status,
    string? ArchivedFrom,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateOnly? ShoppedOn,
    uint Version,
    ShoppingListTotalsRecord Totals,
    IReadOnlyList<ShoppingListItemRecord> Items
)
{
    public static ShoppingListRecord From(ShoppingListDto list) =>
        new(
            list.Id.Value,
            list.OwnerId.Value,
            list.Name.Value,
            list.Store?.Value,
            list.Currency.Name,
            list.Budget,
            list.Status.Name,
            list.ArchivedFrom?.Name,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.CompletedAtUtc,
            list.ShoppedOn,
            list.Version,
            new ShoppingListTotalsRecord(
                list.Totals.PlannedTotal.Amount,
                list.Totals.CartTotal.Amount,
                list.Totals.ItemCount,
                list.Totals.PricedItemCount,
                list.Totals.BudgetStatus.Name
            ),
            [.. list.Items.Select(ShoppingListItemRecord.From)]
        );

    /// <summary>
    /// A use case's list as the response, with its version as the <c>ETag</c>, or the failure's
    /// problem details.
    /// </summary>
    public static Results<Ok<ShoppingListRecord>, ProblemHttpResult> ToResponse(
        Result<ShoppingListDto> result,
        HttpResponse response
    )
    {
        if (result.IsSuccess)
        {
            response.SetETag(result.Value.Version);
        }
        return result.ToOkResult(From);
    }
}

public sealed record ShoppingListTotalsRecord(
    decimal PlannedTotal,
    decimal CartTotal,
    int ItemCount,
    int PricedItemCount,
    string BudgetStatus
);

public sealed record ShoppingListItemRecord(
    Guid Id,
    string Name,
    string Category,
    string? Note,
    decimal? Quantity,
    string? Unit,
    decimal? PriceAmount,
    string? PriceBasis,
    decimal? LineTotal,
    decimal? PricePerBaseUnit,
    string State,
    double Position,
    int AddedBy,
    DateTimeOffset AddedAtUtc,
    int? CheckedBy,
    DateTimeOffset? CheckedAtUtc
)
{
    public static ShoppingListItemRecord From(ShoppingListItemDto item) =>
        new(
            item.Id.Value,
            item.Name.Value,
            item.Category.Name,
            item.Note?.Value,
            item.Quantity,
            item.Unit?.Name,
            item.PriceAmount,
            item.PriceBasis?.Name,
            item.LineTotal,
            item.PricePerBaseUnit,
            item.State.Name,
            item.Position,
            item.AddedBy.Value,
            item.AddedAtUtc,
            item.CheckedBy?.Value,
            item.CheckedAtUtc
        );
}

/// <summary>A list in the lists page or the history: its totals, without its items.</summary>
public sealed record ShoppingListSummaryRecord(
    Guid Id,
    string Name,
    string? Store,
    string Currency,
    decimal? Budget,
    string Status,
    DateTimeOffset UpdatedAtUtc,
    DateOnly? ShoppedOn,
    int ItemCount,
    int CheckedItemCount,
    int PricedItemCount,
    decimal PlannedTotal,
    decimal CartTotal,
    string BudgetStatus
)
{
    public static ShoppingListSummaryRecord From(ShoppingListSummaryDto list) =>
        new(
            list.Id.Value,
            list.Name.Value,
            list.Store?.Value,
            list.Currency.Name,
            list.Budget,
            list.Status.Name,
            list.UpdatedAtUtc,
            list.ShoppedOn,
            list.ItemCount,
            list.CheckedItemCount,
            list.PricedItemCount,
            list.PlannedTotal,
            list.CartTotal,
            list.BudgetStatus.Name
        );
}
