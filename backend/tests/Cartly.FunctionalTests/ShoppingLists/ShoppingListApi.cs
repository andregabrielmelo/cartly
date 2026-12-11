using Cartly.Web.Endpoints.ShoppingLists;

namespace Cartly.FunctionalTests.ShoppingLists;

/// <summary>The shopping list calls the tests share, through a signed-in session.</summary>
public static class ShoppingListApi
{
    public static JsonContent Body(object body) => JsonContent.Create(body);

    public static Task<ShoppingListRecord> CreateAsync(
        TestSession session,
        string name = "Groceries",
        object? extra = null
    ) =>
        session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            "/shopping-lists",
            Body(extra ?? new { name, currency = "BRL" })
        );

    public static Task<ShoppingListRecord> AddItemAsync(
        TestSession session,
        Guid listId,
        object item
    ) =>
        session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            $"/shopping-lists/{listId}/items",
            Body(item)
        );

    public static Task<ShoppingListRecord> CheckAsync(
        TestSession session,
        Guid listId,
        Guid itemId,
        bool isChecked = true
    ) =>
        session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/shopping-lists/{listId}/items/{itemId}",
            Body(new { @checked = isChecked })
        );

    /// <summary>The list, with the users <paramref name="expand"/> names (<c>owner,members</c>).</summary>
    public static Task<ShoppingListRecord> GetAsync(
        TestSession session,
        Guid listId,
        string? expand = null
    ) =>
        session.Client.GetAndDeserializeAsync<ShoppingListRecord>(
            expand is null
                ? $"/shopping-lists/{listId}"
                : $"/shopping-lists/{listId}?expand={expand}"
        );

    /// <summary>A list with a bought item (milk, 4.50) and an item still to buy (eggs, 12.00).</summary>
    public static async Task<ShoppingListRecord> WithCheckedItemAsync(TestSession session)
    {
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk", unitPrice = 4.50m });
        list = await AddItemAsync(session, list.Id, new { name = "Eggs", unitPrice = 12m });
        return await CheckAsync(session, list.Id, list.Items[0].Id);
    }

    public static HttpRequestMessage WithIfMatch(
        HttpMethod method,
        string url,
        string? etag,
        object? body = null
    )
    {
        var request = new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : Body(body),
        };
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }
        return request;
    }
}
