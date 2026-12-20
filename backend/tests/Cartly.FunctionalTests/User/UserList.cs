using Cartly.FunctionalTests.ShoppingLists;
using Cartly.UseCases.Constants;
using Cartly.Web.Endpoints.Users;

namespace Cartly.FunctionalTests.User;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class UserList(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    public sealed record UserPage(List<UserRecord> Items, int Page, int PerPage, int TotalCount);

    [Fact]
    public async Task ReturnsAPageOfUsersGivenUsersRead()
    {
        var target = await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var page = await admin.Client.GetAndDeserializeAsync<UserPage>(
            "/users?page=1&per_page=100"
        );

        page.Items.ShouldContain(item => item.Id == target.Id.Value && item.PhoneNumber == null);
        page.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task SortsAndSearchesBeforePaging()
    {
        var target = await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var newestFirst = await admin.Client.GetAndDeserializeAsync<UserPage>(
            "/users?sort=-id&per_page=1"
        );
        var nobody = await admin.Client.GetAndDeserializeAsync<UserPage>(
            $"/users?q={Guid.NewGuid():N}"
        );
        var adas = await admin.Client.GetAndDeserializeAsync<UserPage>(
            "/users?q=lovelace&sort=-id&per_page=100"
        );

        newestFirst.Items.ShouldHaveSingleItem().Id.ShouldBeGreaterThan(target.Id.Value);
        nobody.TotalCount.ShouldBe(0);
        adas.Items.ShouldContain(item => item.Id == target.Id.Value);
        adas.Items.Select(item => item.Id).ShouldBeInOrder(SortDirection.Descending);
    }

    [Theory]
    [InlineData("sort=email", "sort")]
    [InlineData("sort=-", "sort")]
    public async Task ReturnsBadRequestGivenAnUnknownSort(string query, string field)
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var response = await admin.Client.GetAsync(
            $"/users?{query}",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        ).ShouldContain($"\"{field}\"");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(PaginationConstants.MaxPage + 1)]
    [InlineData(int.MaxValue)]
    public async Task ReturnsBadRequestGivenAnInvalidPage(int page)
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var response = await admin.Client.GetAsync(
            $"/users?page={page}",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["page"]);
    }

    [Fact]
    public async Task ReturnsAnEmptyPageGivenTheHighestPage()
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var page = await admin.Client.GetAndDeserializeAsync<UserPage>(
            $"/users?page={PaginationConstants.MaxPage}&per_page={PaginationConstants.MaxPageSize}"
        );

        page.Items.ShouldBeEmpty();
        page.TotalCount.ShouldBeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task ReturnsForbiddenWithoutUsersRead()
    {
        var (_, member) = await factory.CreateSignedInSessionAsync();

        await member.Client.GetAndEnsureForbiddenAsync("/users");
    }

    [Fact]
    public async Task ReturnsUnauthorizedWhenNotSignedIn()
    {
        await new TestSession(factory).Client.GetAndEnsureUnauthorizedAsync("/users");
    }
}
