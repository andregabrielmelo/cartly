using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication;

/// <summary>A person's ASP.NET Core Identity account, as the use cases see it.</summary>
/// <param name="Roles">Identity role names; <see cref="Authorization.Role.PermissionsFor"/> maps them.</param>
public record AccountDto(
    UserId Id,
    EmailAddress Email,
    bool EmailConfirmed,
    IReadOnlyList<string> Roles
);
