using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Interfaces;

namespace Cartly.Web.Services;

/// <summary><see cref="ICurrentUser"/> read from the current request's session cookie claims.</summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    private IReadOnlySet<string>? _permissions;

    public UserId? Id =>
        int.TryParse(
            _httpContextAccessor.HttpContext?.User.FindFirst(AppClaimTypes.UserId)?.Value,
            out var value
        ) && UserId.TryFrom(value, out var id)
            ? id
            : null;

    public IReadOnlySet<string> Permissions =>
        _permissions ??=
            _httpContextAccessor
                .HttpContext?.User.FindAll(AppClaimTypes.Permission)
                .Select(claim => claim.Value)
                .ToHashSet(StringComparer.Ordinal)
            ?? [];

    public bool HasPermission(string permission) => Permissions.Contains(permission);
}
