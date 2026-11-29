using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.List;
using Microsoft.EntityFrameworkCore;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// The lists page: the lists a user owns or is a member of, with their totals computed in the
/// database from the items' stored line totals.
/// </summary>
public class ListShoppingListsQueryService(ApplicationDatabaseContext db)
    : IListShoppingListsQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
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
                SELECT id, owner_id, name, store, currency, created_at_utc, updated_at_utc, xmin
                FROM shopping_lists
                WHERE owner_id = {0}
                   OR id IN (SELECT shopping_list_id FROM shopping_list_members WHERE user_id = {0})
                """,
                userId.Value
            )
            .AsNoTracking();

        var rows = await lists
            .OrderByDescending(list => list.UpdatedAtUtc)
            .ThenBy(list => list.Id)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(list => new
            {
                list.Id,
                list.Name,
                list.Store,
                list.Currency,
                list.UpdatedAtUtc,
                list.OwnerId,
                OwnerName = _db
                    .UserProfiles.Where(user => user.Id == list.OwnerId)
                    .Select(user => user.Name)
                    .First(),
                ItemCount = list.Items.Count(),
                CheckedItemCount = list.Items.Count(item => item.IsChecked),
                PricedItemCount = list.Items.Count(item => item.LineTotalAmount != null),
                Total = list.Items.Sum(item => item.LineTotalAmount ?? 0m),
                CartTotal = list
                    .Items.Where(item => item.IsChecked)
                    .Sum(item => item.LineTotalAmount ?? 0m),
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => new ShoppingListSummaryDto(
                row.Id,
                row.Name,
                row.Store,
                row.Currency,
                row.UpdatedAtUtc,
                row.ItemCount,
                row.CheckedItemCount,
                row.PricedItemCount,
                row.Total,
                row.CartTotal,
                row.OwnerId == userId ? ShoppingListRole.Owner : ShoppingListRole.Member,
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
