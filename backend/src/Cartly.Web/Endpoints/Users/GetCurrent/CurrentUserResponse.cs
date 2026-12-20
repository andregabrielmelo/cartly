namespace Cartly.Web.Endpoints.Users.GetCurrent;

/// <summary>The signed-in caller's profile and permissions.</summary>
/// <param name="Permissions">What the caller may do - lets clients show or hide actions. The API still enforces every permission itself.</param>
/// <param name="GuestExpiresAt">For a guest account, when it is deleted with its lists; <c>null</c> for a registered account.</param>
public sealed record CurrentUserResponse(
    int Id,
    string Name,
    string Email,
    IReadOnlyList<string> Permissions,
    DateTimeOffset? GuestExpiresAt
);
