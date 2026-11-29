using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.UseCases;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.List;
using Microsoft.EntityFrameworkCore;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// The lists page and the history: the lists a user owns or is a member of, in one status, with
/// their totals computed in the database from the items' stored line totals.
/// </summary>
public class ListShoppingListsQueryService(ApplicationDatabaseContext db)
    : IListShoppingListsQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        ShoppingListStatus status,
        ListOwnership ownership,
        int page,
        int perPage,
        CancellationToken cancellationToken
    )
    {
        // EF Core materializes ShoppingList from this SQL, so it returns every mapped column
        // (snake_case, xmin included); the totals and paging are composed in LINQ on top.
        var lists = _db
            .ShoppingLists.FromSqlRaw(
                """
                SELECT id, owner_id, name, store, currency, budget_amount, status, archived_from,
                       created_at_utc, updated_at_utc, completed_at_utc, completed_by, shopped_on, xmin
                FROM shopping_lists
                WHERE status = {1}
                  AND (owner_id = {0}
                       OR id IN (SELECT shopping_list_id FROM shopping_list_members WHERE user_id = {0}))
                """,
                userId.Value,
                status.ToString()
            )
            .AsNoTracking();
        lists = ownership switch
        {
            ListOwnership.Mine => lists.Where(list => list.OwnerId == userId),
            ListOwnership.Shared => lists.Where(list => list.OwnerId != userId),
            _ => lists,
        };

        var ordered =
            status == ShoppingListStatus.Completed
                ? lists
                    .OrderByDescending(list => list.ShoppedOn)
                    .ThenByDescending(list => list.CompletedAtUtc)
                    .ThenBy(list => list.Id)
                : lists.OrderByDescending(list => list.UpdatedAtUtc).ThenBy(list => list.Id);

        var rows = await ordered
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(list => new
            {
                list.Id,
                list.Name,
                list.Store,
                list.Currency,
                list.BudgetAmount,
                list.Status,
                list.UpdatedAtUtc,
                list.ShoppedOn,
                list.OwnerId,
                OwnerName = _db
                    .UserProfiles.Where(user => user.Id == list.OwnerId)
                    .Select(user => user.Name)
                    .First(),
                MemberRole = list
                    .Members.Where(member => member.UserId == userId)
                    .Select(member => (ShoppingListRole?)member.Role)
                    .FirstOrDefault(),
                ItemCount = list.Items.Count(item =>
                    item.State != ShoppingListItemState.NotPurchased
                ),
                CheckedItemCount = list.Items.Count(item =>
                    item.State == ShoppingListItemState.InCart
                    || item.State == ShoppingListItemState.Purchased
                ),
                PricedItemCount = list.Items.Count(item =>
                    item.State != ShoppingListItemState.NotPurchased && item.LineTotal != null
                ),
                PlannedTotal = list
                    .Items.Where(item => item.State != ShoppingListItemState.NotPurchased)
                    .Sum(item => item.LineTotal ?? 0m),
                CartTotal = list
                    .Items.Where(item =>
                        item.State == ShoppingListItemState.InCart
                        || item.State == ShoppingListItemState.Purchased
                    )
                    .Sum(item => item.LineTotal ?? 0m),
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new ShoppingListSummaryDto(
                row.Id,
                row.Name,
                row.Store,
                row.Currency,
                row.BudgetAmount,
                row.Status,
                row.UpdatedAtUtc,
                row.ShoppedOn,
                row.ItemCount,
                row.CheckedItemCount,
                row.PricedItemCount,
                row.PlannedTotal,
                row.CartTotal,
                BudgetStatus.For(
                    row.BudgetAmount is not null
                        ? Money.Rounded(row.BudgetAmount.Value, row.Currency)
                        : null,
                    Money.Rounded(row.PlannedTotal, row.Currency),
                    row.PricedItemCount
                ),
                row.OwnerId == userId
                    ? ShoppingListRole.Owner
                    : row.MemberRole ?? ShoppingListRole.Viewer,
                row.OwnerName
            ))
            .ToList();

        var totalCount = await lists.CountAsync(cancellationToken);
        var totalPages = (int)Math.Ceiling(totalCount / (double)perPage);
        return new PagedResult<ShoppingListSummaryDto>(
            items,
            page,
            perPage,
            totalCount,
            totalPages
        );
    }
}
