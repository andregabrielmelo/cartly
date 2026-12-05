using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <see cref="SeedData"/> creates the development data: a confirmed admin who can sign in, the
/// members, random lists that every member owns and some the admin is on, and nothing more on a
/// second run.
/// </summary>
public class SeedDataInitialize(PostgresDatabaseFixture database) : BaseEfRepoTestFixture(database)
{
    [Fact]
    public async Task SeedsTheAdminTheMembersAndTheirListsOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var userManager = Services.GetRequiredService<UserManager<ApplicationUser>>();

        await SeedData.InitializeAsync(Services, cancellationToken);
        var listCount = await DbContext.ShoppingLists.CountAsync(cancellationToken);
        await SeedData.InitializeAsync(Services, cancellationToken);

        var admin = await userManager.FindByEmailAsync(SeedData.AdminEmail);
        admin.ShouldNotBeNull();
        admin.EmailConfirmed.ShouldBeTrue();
        (await userManager.GetRolesAsync(admin)).ShouldBe([Role.Admin.Name]);
        (
            await Services
                .GetRequiredService<IIdentityService>()
                .CheckPasswordAsync(
                    new EmailAddress(SeedData.AdminEmail),
                    SeedData.AdminPassword,
                    cancellationToken
                )
        ).IsSuccess.ShouldBeTrue();

        (await userManager.GetUsersInRoleAsync(Role.Member.Name)).Count.ShouldBe(
            SeedData.NumberOfSeedUsers
        );
        (await DbContext.UserProfiles.CountAsync(cancellationToken)).ShouldBe(
            SeedData.NumberOfSeedUsers + 1
        );

        (await DbContext.ShoppingLists.CountAsync(cancellationToken)).ShouldBe(listCount);
        var lists = await DbContext
            .ShoppingLists.Include(list => list.Members)
            .Include(list => list.Items)
            .ToListAsync(cancellationToken);
        var adminProfileId = admin.ProfileId;
        var owners = lists.Select(list => list.OwnerId).ToHashSet();
        (
            await DbContext
                .UserProfiles.Select(profile => profile.Id)
                .ToListAsync(cancellationToken)
        ).ShouldAllBe(id => owners.Contains(id));
        lists.ShouldContain(list =>
            list.OwnerId != adminProfileId
            && list.Members.Any(member => member.UserId == adminProfileId)
        );
        lists.ShouldAllBe(list => list.Items.Count >= 3);
    }
}
