using System.Text.Json;

namespace Cartly.FunctionalTests;

/// <summary>A problem details response's <c>detail</c>, the message the client shows.</summary>
public static class ProblemDetail
{
    public static async Task<string?> OfAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        return body.GetProperty("detail").GetString();
    }
}
