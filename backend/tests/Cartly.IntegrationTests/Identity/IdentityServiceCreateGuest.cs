using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Interfaces;

namespace Cartly.IntegrationTests.Identity;

public class IdentityServiceCreateGuest(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private IIdentityService Identity => Services.GetRequiredService<IIdentityService>();

    [Fact]
    public async Task CreatesAConfirmedAccountInTheGuestRoleAtAReservedDomain()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        var created = await Identity.CreateGuestAsync(UserName.From("Guest"), cancellationToken);

        var account = await Identity.GetUserAsync(created.ShouldSucceed(), cancellationToken);
        account.ShouldNotBeNull();
        account.EmailConfirmed.ShouldBeTrue();
        account.Roles.ShouldBe([Role.Guest.Name]);
        account.Email.Address.ShouldEndWith($"@{GuestConstants.EmailDomain}");
    }

    [Fact]
    public async Task GivesTheAccountNoPasswordToSignInWith()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var created = await Identity.CreateGuestAsync(UserName.From("Guest"), cancellationToken);
        var account = await Identity.GetUserAsync(created.ShouldSucceed(), cancellationToken);

        var signIn = await Identity.CheckPasswordAsync(account!.Email, "", cancellationToken);

        signIn.ShouldFailWith(AccountErrors.WrongCredentials);
    }

    [Fact]
    public async Task ListsTheGuestsAndNoOneElseInTheGuestRole()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var guest = (
            await Identity.CreateGuestAsync(UserName.From("Guest"), cancellationToken)
        ).ShouldSucceed();
        var member = (
            await Identity.CreateUserAsync(
                UserName.From("Ada"),
                NewEmail(),
                "correct horse battery staple",
                cancellationToken
            )
        ).ShouldSucceed();
        await Identity.AddToRolesAsync(member, [Role.Member], cancellationToken);

        var guests = await Identity.ListUserIdsInRoleAsync(Role.Guest, cancellationToken);

        guests.ShouldContain(guest);
        guests.ShouldNotContain(member);
    }
}
