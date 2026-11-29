using Cartly.UseCases.ShoppingLists;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>
/// A list with its items and totals. <c>version</c> is also sent as the <c>ETag</c> header;
/// <c>yourRole</c> is the caller's (Owner or Member), and <c>people</c> the owner and
/// members. An item's <c>addedBy</c> or <c>checkedBy</c> who isn't among them is a former member.
/// </summary>
public sealed record ShoppingListRecord(
    Guid Id,
    int OwnerId,
    string Name,
    string? Store,
    string Currency,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint Version,
    ShoppingListTotalsRecord Totals,
    IReadOnlyList<ShoppingListItemRecord> Items,
    string YourRole,
    IReadOnlyList<ShoppingListPersonRecord> People
)
{
    public static ShoppingListRecord From(ShoppingListDto list) =>
        new(
            list.Id.Value,
            list.OwnerId.Value,
            list.Name.Value,
            list.Store?.Value,
            list.Currency.Name,
            list.CreatedAtUtc,
            list.UpdatedAtUtc,
            list.Version,
            new ShoppingListTotalsRecord(
                list.Totals.Total.Amount,
                list.Totals.CartTotal.Amount,
                list.Totals.ItemCount,
                list.Totals.PricedItemCount
            ),
            [.. list.Items.Select(ShoppingListItemRecord.From)],
            list.YourRole.ToString(),
            [
                .. list.People.Select(person => new ShoppingListPersonRecord(
                    person.UserId.Value,
                    person.Name.Value,
                    person.Role.ToString()
                )),
            ]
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
