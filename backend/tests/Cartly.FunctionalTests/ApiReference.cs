namespace Cartly.FunctionalTests;

/// <summary>
/// The API reference is public in every environment (these tests run as "Testing"): the OpenAPI
/// document and Scalar's page answer without a session. Swagger UI is Development only.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ApiReference(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ServesTheOpenApiDocumentAnonymously()
    {
        var response = await factory
            .CreateClient()
            .GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var document = await response.Content.ReadAsStringAsync(
            TestContext.Current.CancellationToken
        );
        document.ShouldContain("\"/auth/login\"");
    }

    [Fact]
    public async Task ServesScalarsPageAnonymously()
    {
        var response = await factory
            .CreateClient()
            .GetAsync("/scalar/v1", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
    }

    [Fact]
    public async Task DoesNotServeSwaggerUiOutsideDevelopment()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureNotFoundAsync("/swagger");
    }
}
