using Cartly.UseCases;
using Cartly.UseCases.Sorting;
using Cartly.UseCases.Users;
using Cartly.UseCases.Users.ListUsers;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// The users query against Postgres: its raw SQL, the search (<c>unaccent</c> and <c>ILIKE</c>),
/// the order and the count. Each test searches for a token of its own, since the class's tests
/// share one database.
/// </summary>
public class ListUsersQueryServiceList(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static readonly SortOrder<UserSortField> ById = new(UserSortField.Id);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReadsSavedUsersThroughItsRawSql()
    {
        // FromSqlRaw must list every mapped column by its snake_case name: a renamed or added
        // column only breaks it at runtime, so run it for real.
        var user = NewUser();
        user.UpdatePhoneNumber(new PhoneNumber("+1", "555 0100", null));
        await GetRepository<User>().AddAsync(user, CancellationToken);

        var page = await ListAsync(1, 1000, ById, string.Empty);

        var listed = page.Items.Single(item => item.Id == user.Id);
        listed.PhoneNumber.ShouldBe(user.PhoneNumber);
    }

    [Fact]
    public async Task SearchesNamesIgnoringCaseAndAccents()
    {
        var token = Token();
        var water = await AddUserAsync($"Água {token}");
        await AddUserAsync($"Bread {token}");

        var page = await ListAsync(1, 10, ById, $"AGUA {token}");

        page.Items.Select(user => user.Id).ShouldBe([water.Id]);
        page.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task TreatsABlankSearchAsNone()
    {
        // The name has no spaces, so only an unfiltered page can contain it.
        var user = await AddUserAsync(Token());

        var page = await ListAsync(1, 100, new(UserSortField.Id, Descending: true), "   ");

        page.Items.Select(item => item.Id).ShouldContain(user.Id);
    }

    [Fact]
    public async Task TakesWildcardsInTheSearchLiterally()
    {
        var token = Token();
        var percent = await AddUserAsync($"{token} 100%");
        await AddUserAsync($"{token} 1000");
        var underscore = await AddUserAsync($"{token} a_b");
        await AddUserAsync($"{token} axb");
        var backslash = await AddUserAsync($@"{token} a\b");

        (await ListAsync(1, 10, ById, $"{token} 100%"))
            .Items.Select(user => user.Id)
            .ShouldBe([percent.Id]);
        (await ListAsync(1, 10, ById, $"{token} a_b"))
            .Items.Select(user => user.Id)
            .ShouldBe([underscore.Id]);
        (await ListAsync(1, 10, ById, $@"{token} a\b"))
            .Items.Select(user => user.Id)
            .ShouldBe([backslash.Id]);
    }

    [Fact]
    public async Task RefusesAnUnknownSortField()
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() =>
            ListAsync(1, 10, new((UserSortField)99), string.Empty)
        );
    }

    [Fact]
    public async Task SortsByNameThenById()
    {
        var token = Token();
        var bob = await AddUserAsync($"{token} Bob");
        var firstAda = await AddUserAsync($"{token} Ada");
        var secondAda = await AddUserAsync($"{token} Ada");

        var ascending = await ListAsync(1, 10, new(UserSortField.Name), token);
        var descending = await ListAsync(1, 10, new(UserSortField.Name, Descending: true), token);

        ascending.Items.Select(user => user.Id).ShouldBe([firstAda.Id, secondAda.Id, bob.Id]);
        descending.Items.Select(user => user.Id).ShouldBe([bob.Id, firstAda.Id, secondAda.Id]);
    }

    [Fact]
    public async Task PagesTheSearchResultsAndCountsThemAll()
    {
        var token = Token();
        var users = new List<User>();
        for (var i = 0; i < 5; i++)
        {
            users.Add(await AddUserAsync($"{token} {i}"));
        }

        var page = await ListAsync(2, 2, new(UserSortField.Id, Descending: true), token);

        page.Items.Select(user => user.Id).ShouldBe([users[2].Id, users[1].Id]);
        page.TotalCount.ShouldBe(5);
        page.TotalPages.ShouldBe(3);
    }

    private static string Token() => Guid.NewGuid().ToString("N")[..12];

    private async Task<User> AddUserAsync(string name)
    {
        var user = User.Create(UserName.From(name));
        await GetRepository<User>().AddAsync(user, CancellationToken);
        return user;
    }

    private Task<PagedResult<UserDto>> ListAsync(
        int page,
        int perPage,
        SortOrder<UserSortField> sort,
        string search
    ) =>
        Services
            .GetRequiredService<IListUsersQueryService>()
            .ListAsync(page, perPage, sort, search, CancellationToken);
}
