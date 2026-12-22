using Ardalis.SmartEnum;

namespace Cartly.UseCases.Authorization;

/// <summary>
/// The roles accounts can have, and what each one may do. Accounts hold them as ASP.NET Core
/// Identity roles: the <c>Name</c> is the Identity role name, and the <c>Value</c> its seeded id
/// (the migrations seed <c>List</c>). Identity's claims factory writes the permissions into the
/// session at sign-in and at every security stamp check, so a role change reaches the user within
/// that interval (five minutes). Ownership
/// ("update your own profile") is not a permission: handlers check it against
/// <c>ICurrentUser.Id</c>.
/// </summary>
public sealed class Role : SmartEnum<Role>
{
    /// <summary>May manage every user.</summary>
    public static readonly Role Admin = new(nameof(Admin), 1, [.. Permission.List]);

    /// <summary>
    /// A registered user: may read and update their own profile, and invite people by email.
    /// Every account made by registering.
    /// </summary>
    public static readonly Role Member = new(nameof(Member), 2, [Permission.InvitationsEmail]);

    /// <summary>
    /// A throwaway account made by "Try it as a guest", deleted with its lists after
    /// <c>GuestConstants.Lifetime</c>. It may do what a member does on lists, but send no email
    /// (ADR 048).
    /// </summary>
    public static readonly Role Guest = new(nameof(Guest), 3, []);

    private Role(string name, int value, IReadOnlyList<Permission> permissions)
        : base(name, value) => Permissions = permissions;

    /// <summary>What this role may do.</summary>
    public IReadOnlyList<Permission> Permissions { get; }

    /// <summary>
    /// The permissions an account's Identity roles grant, without duplicates, ordered by their
    /// claim. A role name not defined here (added in the database only) grants nothing.
    /// </summary>
    public static IReadOnlyList<Permission> PermissionsFor(IEnumerable<string> roleNames) =>
        roleNames
            .Select(name => TryFromName(name, out var role) ? role : null)
            .OfType<Role>()
            .SelectMany(role => role.Permissions)
            .Distinct()
            .OrderBy(permission => permission.Value, StringComparer.Ordinal)
            .ToList();
}
