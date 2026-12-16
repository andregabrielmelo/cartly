using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.UseCases.Sorting;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// The lists page: the lists a user owns or is a member of, searched by name and store in SQL,
/// then sorted, paged and projected in LINQ, with their totals computed in the database from the
/// items' stored line totals, and the owner's name joined from the profiles.
/// </summary>
public class ListShoppingListsQueryService(ApplicationDatabaseContext db)
    : IListShoppingListsQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        int page,
        int perPage,
        SortOrder<ShoppingListSortField> sort,
        string search,
        CancellationToken cancellationToken
    )
    {
        // EF Core materializes ShoppingList from this SQL, so it returns every mapped column
        // (snake_case); the totals and paging are composed in LINQ on top. An empty search
        // matches every list; unaccent and ILIKE ignore accents and case.
        var lists = _db
            .ShoppingLists.FromSqlRaw(
                """
                SELECT id, owner_id, name, store, currency, created_at_utc, updated_at_utc, version
                FROM shopping_lists
                WHERE (
                        owner_id = {0}
                        OR id IN (SELECT shopping_list_id FROM shopping_list_members WHERE user_id = {0})
                    )
                  AND (
                        {1} = ''
                        OR unaccent(name) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\'
                        OR unaccent(coalesce(store, '')) ILIKE '%' || unaccent({1}) || '%' ESCAPE '\'
                    )
                """,
                userId.Value,
                SearchPatterns.Literal(search)
            )
            .AsNoTracking()
            .ApplyOrdering(sort);

        var pageOfLists = lists.Skip((page - 1) * perPage).Take(perPage);
        // Every list has its owner: owner_id is a cascading foreign key to the profiles.
        var items = await (
            from list in pageOfLists
            join owner in _db.UserProfiles on list.OwnerId equals owner.Id
            select new ShoppingListSummaryDto(
                list.Id,
                list.Name,
                list.Store,
                list.Currency,
                list.UpdatedAtUtc,
                list.Items.Count,
                list.Items.Count(item => item.IsChecked),
                list.Items.Count(item => item.LineTotalAmount != null),
                list.Items.Sum(item => item.LineTotalAmount ?? 0m),
                list.Items.Where(item => item.IsChecked).Sum(item => item.LineTotalAmount ?? 0m),
                list.OwnerId == userId ? ShoppingListRole.Owner : ShoppingListRole.Member,
                owner.Name
            )
        ).ToListAsync(cancellationToken);

        // The caller's lists only, counted with the same filter as the page. The page and the
        // count are two statements, which under Read Committed can see different snapshots, so a
        // concurrent change can make the count off by one; that's accepted for a list page. EF Core
        // leaves the order out of a count.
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
