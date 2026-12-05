using Cartly.UseCases;
using Cartly.UseCases.Sorting;
using Cartly.UseCases.Users;
using Cartly.UseCases.Users.ListUsers;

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

        // Every order ends with the id, so pages never overlap or skip a user.
        var ordered = (sort.Field, sort.Descending) switch
        {
            (UserSortField.Name, false) => users.OrderBy(user => user.Name).ThenBy(user => user.Id),
            (UserSortField.Name, true) => users
                .OrderByDescending(user => user.Name)
                .ThenBy(user => user.Id),
            (UserSortField.Id, false) => users.OrderBy(user => user.Id),
            (UserSortField.Id, true) => users.OrderByDescending(user => user.Id),
            // Only a bug reaches this: the endpoint accepts only the enum's names.
            _ => throw new ArgumentOutOfRangeException(
                nameof(sort),
                sort.Field,
                "Unknown sort field."
            ),
        };

        var items = await ordered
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
