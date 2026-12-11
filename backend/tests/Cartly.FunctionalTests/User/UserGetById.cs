using System.Text.Json;
using Cartly.FunctionalTests.ShoppingLists;
using Cartly.Web.Endpoints.Users;

namespace Cartly.FunctionalTests.User;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class UserGetById(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsTheUserGivenUsersRead()
    {
        var target = await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var user = await admin.Client.GetAndDeserializeAsync<UserRecord>(
            $"/users/{target.Id.Value}"
        );

        user.Id.ShouldBe(target.Id.Value);
        user.Name.ShouldBe(target.Name.Value);
        user.PhoneNumber.ShouldBeNull(); // no phone number: null, not an empty one
    }

    [Fact]
    public async Task ReturnsForbiddenWithoutUsersRead()
    {
        var target = await factory.CreateUserAsync();
        var (_, member) = await factory.CreateSignedInSessionAsync();

        await member.Client.GetAndEnsureForbiddenAsync($"/users/{target.Id.Value}");
    }

    [Fact]
    public async Task ReturnsNotFoundGivenAnUnknownId()
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        await admin.Client.GetAndEnsureNotFoundAsync("/users/999999");
    }

    [Fact]
    public async Task ReturnsBadRequestGivenIdZero()
    {
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        await admin.Client.GetAndEnsureBadRequestAsync("/users/0");
    }

    [Fact]
    public async Task ReturnsOnlyTheRequestedFields()
    {
        var target = await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var body = await admin.Client.GetAndDeserializeAsync<JsonElement>(
            $"/users/{target.Id.Value}?fields=phoneNumber"
        );

        body.EnumerateObject()
            .Select(property => property.Name)
            .ShouldBe(["id", "phoneNumber"], ignoreOrder: true);
        body.GetProperty("id").GetInt32().ShouldBe(target.Id.Value);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnUnknownField()
    {
        var target = await factory.CreateUserAsync();
        var (_, admin) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var response = await admin.Client.GetAsync(
            $"/users/{target.Id.Value}?fields=email",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["fields"]);
    }
}
