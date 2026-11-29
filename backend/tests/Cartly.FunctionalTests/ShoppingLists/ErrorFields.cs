using System.Text.Json;

namespace Cartly.FunctionalTests.ShoppingLists;

/// <summary>The fields a 400's <c>errors</c> map names, from FastEndpoints or the use case.</summary>
public static class ErrorFields
{
    public static async Task<IReadOnlyList<string>> OfAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        return [.. body.GetProperty("errors").EnumerateObject().Select(field => field.Name)];
    }
}
