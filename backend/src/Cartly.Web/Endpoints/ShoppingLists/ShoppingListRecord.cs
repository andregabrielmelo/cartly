using System.Globalization;
using Cartly.UseCases.ShoppingLists;
using Cartly.Web.Endpoints.ShoppingListItems;
using Cartly.Web.Endpoints.ShoppingListMembers;
using Cartly.Web.Endpoints.Users;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>
/// A list: its properties, items, totals and members. <c>version</c> is also sent as the
/// <c>ETag</c> header. <c>owner</c> and each member's <c>user</c> carry their names when the list is
/// read (GET), and are null in a write's response. An item's <c>addedBy</c> or <c>checkedBy</c>
/// who is neither the owner nor a member is a former member.
/// </summary>
public sealed record ShoppingListRecord(
    Guid Id,
    int OwnerId,
    string Name,
    string? Store,
    string Currency,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int Version,
    ShoppingListTotalsRecord Totals,
    UserRecord? Owner,
    IReadOnlyList<ShoppingListItemRecord> Items,
    IReadOnlyList<ShoppingListMemberRecord> Members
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
            list.Owner == null ? null : UserRecord.From(list.Owner),
            [.. list.Items.Select(ShoppingListItemRecord.From)],
            [
                .. list.Members.Select(member => new ShoppingListMemberRecord(
                    member.UserId.Value,
                    member.JoinedAtUtc,
                    member.User == null ? null : UserRecord.From(member.User)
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
            response.Headers.ETag =
                $"\"{result.Value.Version.ToString(CultureInfo.InvariantCulture)}\"";
        }
        return result.ToOkResult(From);
    }

    /// <summary>Spike: <see cref="ToResponse(Result{ShoppingListDto}, HttpResponse)"/> for a union result.</summary>
    public static Results<Ok<ShoppingListRecord>, ProblemHttpResult> ToResponse(
        SharedKernel.Results.Result<ShoppingListDto> result,
        HttpResponse response
    )
    {
        ArgumentNullException.ThrowIfNull(response);
        if (result.Value is ShoppingListDto list)
        {
            response.Headers.ETag = $"\"{list.Version.ToString(CultureInfo.InvariantCulture)}\"";
        }
        return result.ToOkResult(From);
    }
}
