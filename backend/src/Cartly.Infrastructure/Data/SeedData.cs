using System.Security.Cryptography;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cartly.Infrastructure.Data;

/// <summary>
/// Development-only demo data (see DatabaseConfigurations.StartDatabase): an admin you sign in
/// with, members with random passwords, and random shopping lists, some shared with the admin.
/// The accounts are created with Identity's <see cref="UserManager{TUser}"/>, already confirmed,
/// and the lists through the aggregate's own methods, so the data is as valid as real data. It
/// takes the scope's services, so the caller (Web) needs no reference to ASP.NET Core Identity.
/// </summary>
public static class SeedData
{
    public const int NumberOfSeedUsers = 25;

    /// <summary>The account to sign in with locally; it has the Admin role.</summary>
    public const string AdminEmail = "admin@example.com";
    public const string AdminPassword = "Admin123!";

    private static readonly string[] ListNames =
    [
        "Weekly groceries",
        "Barbecue",
        "Breakfast",
        "Party",
        "Cleaning supplies",
        "Monthly shopping",
        "Dinner tonight",
        "Picnic",
    ];

    private static readonly string[] StoreNames =
    [
        "Corner market",
        "Central supermarket",
        "Farmers market",
        "Wholesale club",
    ];

    private static readonly string[] Notes =
    [
        "Ripe ones",
        "The big pack",
        "No sugar",
        "Organic if possible",
        "Check the date",
    ];

    // Name, unit, quantity range and unit price range (in BRL; other currencies get a fifth).
    private static readonly (
        string Name,
        MeasurementUnit Unit,
        decimal MinQuantity,
        decimal MaxQuantity,
        decimal MinPrice,
        decimal MaxPrice
    )[] Catalog =
    [
        ("Rice", MeasurementUnit.Pack, 1, 2, 18, 32),
        ("Beans", MeasurementUnit.Pack, 1, 3, 7, 12),
        ("Coffee", MeasurementUnit.Pack, 1, 2, 15, 30),
        ("Milk", MeasurementUnit.Liter, 1, 6, 4, 7),
        ("Eggs", MeasurementUnit.Pack, 1, 2, 12, 22),
        ("Bread", MeasurementUnit.Piece, 1, 2, 6, 12),
        ("Bananas", MeasurementUnit.Kilogram, 0.5m, 2, 4, 8),
        ("Apples", MeasurementUnit.Kilogram, 0.5m, 2, 7, 13),
        ("Tomatoes", MeasurementUnit.Kilogram, 0.5m, 1.5m, 6, 11),
        ("Onions", MeasurementUnit.Kilogram, 0.5m, 1.5m, 4, 8),
        ("Ground beef", MeasurementUnit.Kilogram, 0.5m, 2, 35, 50),
        ("Chicken breast", MeasurementUnit.Kilogram, 0.5m, 2, 18, 28),
        ("Cheese", MeasurementUnit.Gram, 150, 500, 0.05m, 0.09m),
        ("Ham", MeasurementUnit.Gram, 150, 400, 0.04m, 0.07m),
        ("Olive oil", MeasurementUnit.Milliliter, 250, 500, 0.06m, 0.1m),
        ("Orange juice", MeasurementUnit.Liter, 1, 2, 9, 15),
        ("Pasta", MeasurementUnit.Pack, 1, 4, 4, 9),
        ("Tomato sauce", MeasurementUnit.Piece, 1, 4, 3, 6),
        ("Toilet paper", MeasurementUnit.Pack, 1, 2, 15, 28),
        ("Dish soap", MeasurementUnit.Piece, 1, 3, 2, 5),
        ("Laundry detergent", MeasurementUnit.Piece, 1, 2, 18, 35),
        ("Yogurt", MeasurementUnit.Piece, 2, 6, 3, 6),
        ("Butter", MeasurementUnit.Piece, 1, 2, 9, 16),
        ("Sparkling water", MeasurementUnit.Liter, 1.5m, 6, 2, 4),
    ];

    /// <summary>Seeds the data, unless the database already has profiles.</summary>
    public static async Task InitializeAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default
    )
    {
        var dbContext = services.GetRequiredService<ApplicationDatabaseContext>();
        if (await dbContext.UserProfiles.AnyAsync(cancellationToken))
            return; // DB has been seeded

        await PopulateTestDataAsync(services, cancellationToken);
    }

    /// <summary>
    /// Creates the admin and <see cref="NumberOfSeedUsers"/> members (confirmed, the members with
    /// random passwords nobody knows), then 1 to 3 random lists per member and 2 for the admin,
    /// shared at random, the admin on some of the members' lists.
    /// </summary>
    public static async Task PopulateTestDataAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default
    )
    {
        var dbContext = services.GetRequiredService<ApplicationDatabaseContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();

        // The accounts. Each profile is saved with its account (one SaveChanges, through the
        // account's Profile), which assigns the profile's id. The email is also the user name, as
        // in IdentityService.CreateUserAsync.
        var accounts = Enumerable
            .Range(1, NumberOfSeedUsers)
            .Select(i =>
                (
                    Name: $"User {i}",
                    Email: $"user{i}@example.com",
                    Password: RandomNumberGenerator.GetHexString(32),
                    Role: Role.Member
                )
            )
            .Prepend(("Admin", AdminEmail, AdminPassword, Role.Admin));
        var profiles = new List<User>();
        foreach (var (name, email, password, role) in accounts)
        {
            var profile = User.Create(UserName.From(name));
            var account = new ApplicationUser
            {
                ProfileId = profile.Id,
                Profile = profile,
                UserName = email,
                Email = email,
                EmailConfirmed = true,
            };

            var result = await userManager.CreateAsync(account, password);
            if (result.Succeeded)
            {
                result = await userManager.AddToRoleAsync(account, role.Name);
            }
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Seeding {email} failed: {string.Join("; ", result.Errors.Select(error => error.Description))}"
                );
            }
            profiles.Add(profile);
        }

        // The lists: the admin's two first, then each member's. The admin is always on the first
        // member's list and, at random, on others.
        var admin = profiles[0];
        var members = profiles[1..];
        var owners = Enumerable
            .Repeat(admin, 2)
            .Concat(
                members.SelectMany(member => Enumerable.Repeat(member, Random.Shared.Next(1, 4)))
            );
        var adminIsOnAMembersList = false;
        foreach (var owner in owners)
        {
            var currency = Random.Shared.Next(5) switch
            {
                0 => Currency.USD,
                1 => Currency.EUR,
                _ => Currency.BRL,
            };
            var list = ShoppingList.Create(
                owner.Id,
                ShoppingListName.From(ListNames[Random.Shared.Next(ListNames.Length)]),
                currency,
                Random.Shared.Next(4) == 0
                    ? null
                    : StoreName.From(StoreNames[Random.Shared.Next(StoreNames.Length)])
            );

            var products = Catalog
                .OrderBy(_ => Random.Shared.Next())
                .Take(Random.Shared.Next(3, 13));
            foreach (var product in products)
            {
                var amount =
                    product.MinQuantity
                    + (decimal)Random.Shared.NextDouble()
                        * (product.MaxQuantity - product.MinQuantity);
                var quantity = Quantity.Create(
                    product.Unit.AllowsFraction
                        ? Math.Round(amount, Quantity.MaxDecimals)
                        : Math.Round(amount),
                    product.Unit
                );
                var price =
                    (
                        product.MinPrice
                        + (decimal)Random.Shared.NextDouble()
                            * (product.MaxPrice - product.MinPrice)
                    ) * (currency == Currency.BRL ? 1m : 0.2m);
                var unitPrice = Money.Create(Math.Max(currency.Round(price), 0.01m), currency);
                if (!quantity.IsSuccess || !unitPrice.IsSuccess)
                {
                    throw new InvalidOperationException($"Seeding the item {product.Name} failed.");
                }

                var itemId = ShoppingListItemId.New();
                var added = list.AddItem(
                    itemId,
                    ShoppingListItemName.From(product.Name),
                    Random.Shared.Next(5) == 0
                        ? ShoppingListItemNote.From(Notes[Random.Shared.Next(Notes.Length)])
                        : null,
                    quantity.Value,
                    Random.Shared.Next(10) < 7 ? unitPrice.Value : null,
                    owner.Id,
                    now
                );
                var checkedResult =
                    added.IsSuccess && Random.Shared.Next(10) < 3
                        ? list.SetItemChecked(itemId, true, owner.Id, now)
                        : added;
                if (!checkedResult.IsSuccess)
                {
                    throw new InvalidOperationException($"Seeding the item {product.Name} failed.");
                }
            }

            var isAdmins = owner == admin;
            var others = members
                .Where(member => member != owner)
                .OrderBy(_ => Random.Shared.Next())
                .Take(isAdmins ? Random.Shared.Next(2, 4) : Random.Shared.Next(0, 3))
                .ToList();
            if (!isAdmins && (!adminIsOnAMembersList || Random.Shared.Next(2) == 0))
            {
                others.Add(admin);
                adminIsOnAMembersList = true;
            }
            foreach (var other in others)
            {
                if (!list.AddMember(other.Id, now).IsSuccess)
                {
                    throw new InvalidOperationException($"Seeding a member of {list.Name} failed.");
                }
            }

            dbContext.ShoppingLists.Add(list);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
