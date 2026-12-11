using System.Text.Json;

namespace Cartly.FunctionalTests.ShoppingLists;

/// <summary>
/// What a 400 names: the fields of its <c>errors</c> map (from FastEndpoints, or empty for an
/// error that names none) and the error codes of its <c>codes</c> map (from the domain or a use
/// case), which the client ties to a form field.
/// </summary>
public static class ErrorFields
{
    public static async Task<IReadOnlyList<string>> OfAsync(HttpResponseMessage response) =>
        await KeysAsync(response, "errors");

    public static async Task<IReadOnlyList<string>> CodesOfAsync(HttpResponseMessage response) =>
        await KeysAsync(response, "codes");

    private static async Task<IReadOnlyList<string>> KeysAsync(
        HttpResponseMessage response,
        string property
    )
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        return body.TryGetProperty(property, out var map)
            ? [.. map.EnumerateObject().Select(entry => entry.Name)]
            : [];
    }
}
