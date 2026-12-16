using Cartly.UseCases;
using Cartly.UseCases.Sorting;
using Cartly.UseCases.Users;
using Cartly.UseCases.Users.List;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>
/// A service for listing users: searched by name in SQL, then sorted, paged and projected in
/// LINQ on top.
/// </summary>
/// <param name="db">The application database context. You can use EF, Dapper, SqlClient, etc. for queries</param>
public class ListUsersQueryService(ApplicationDatabaseContext db) : IListUsersQueryService
{
    private readonly ApplicationDatabaseContext _db = db;

    public async Task<PagedResult<UserDto>> ListAsync(
        int page,
        int perPage,
        SortOrder<UserSortField> sort,
        string search,
        CancellationToken cancellationToken
    )
    {
        // EF Core materializes User from this SQL, so it must return every mapped column
        // (snake_case names, see UseSnakeCaseNamingConvention) - not just the projected ones.
        // An empty search matches every user; unaccent and ILIKE ignore accents and case.
        var users = _db
            .UserProfiles.FromSqlRaw(
                """
                SELECT id, name, created_at_utc, phone_number_country_code, phone_number_number, phone_number_extension
                FROM users
                WHERE {0} = '' OR unaccent(name) ILIKE '%' || unaccent({0}) || '%' ESCAPE '\'
                """,
                SearchPatterns.Literal(search)
            )
            .AsNoTracking();

        var ordered = sort.Field switch
        {
            UserSortField.Name => users.OrderBy(user => user.Name, sort.Descending),
            UserSortField.Id => users.OrderBy(user => user.Id, sort.Descending),
            // Only a bug reaches this: the endpoint accepts only the enum's names.
            _ => throw new ArgumentOutOfRangeException(
                nameof(sort),
                sort.Field,
                "Unknown sort field."
            ),
        };

        // Every order ends with the id, so pages never overlap or skip a user. EF Core leaves
        // the second id out when the users are already sorted by it.
        var items = await ordered
            .ThenBy(user => user.Id)
            .Skip((page - 1) * perPage)
            .Take(perPage)
            .Select(user => new UserDto(user.Id, user.Name, user.PhoneNumber))
            .ToListAsync(cancellationToken);

        // Counted with the same search as the page.
        int totalCount = await users.CountAsync(cancellationToken);
        int totalPages = (int)Math.Ceiling(totalCount / (double)perPage);
        return new PagedResult<UserDto>(items, page, perPage, totalCount, totalPages);
    }
}
