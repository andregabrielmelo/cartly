namespace Cartly.Web.Endpoints.Users.GetCurrent;

/// <summary>The signed-in caller's profile and permissions.</summary>
/// <param name="Permissions">What the caller may do - lets clients show or hide actions. The API still enforces every permission itself.</param>
public sealed record CurrentUserResponse(
    int Id,
    string Name,
    string Email,
    IReadOnlyList<string> Permissions
);
