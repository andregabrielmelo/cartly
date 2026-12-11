using System.Text.Json;
using Cartly.FunctionalTests.ShoppingLists;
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

    [Fact]
    public async Task ReturnsOnlyTheRequestedFieldsOfEachUser()
    {
        await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var body = await admin.Client.GetAndDeserializeAsync<JsonElement>("/users?fields=NAME");

        foreach (var user in body.GetProperty("items").EnumerateArray())
        {
            user.EnumerateObject()
                .Select(property => property.Name)
                .ShouldBe(["id", "name"], ignoreOrder: true);
        }
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnUnknownField()
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var response = await admin.Client.GetAsync(
            "/users?fields=email",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["fields"]);
    }
}
