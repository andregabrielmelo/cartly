using Cartly.UseCases.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>The user behind a list's owner or member, by name.</summary>
public sealed record UserSummaryRecord(int Id, string Name)
{
    public static UserSummaryRecord? From(UserSummaryDto? user) =>
        user is null ? null : new(user.Id.Value, user.Name.Value);
}
