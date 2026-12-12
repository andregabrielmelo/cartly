using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Interfaces;

namespace Cartly.IntegrationTests.Identity;

public class IdentityServiceCheckPassword(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private const string Password = "correct horse battery staple";

    private IIdentityService Identity => Services.GetRequiredService<IIdentityService>();

    private async Task<EmailAddress> AccountAsync(bool emailConfirmed)
    {
        var email = NewEmail();
        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            email,
            Password,
            TestContext.Current.CancellationToken
        );
        (
            await Identity.AddToRolesAsync(
                created.ShouldSucceed(),
                [Role.Admin],
                TestContext.Current.CancellationToken
            )
        ).ShouldSucceed();
        if (emailConfirmed)
        {
            await ConfirmEmailAsync(created.ShouldSucceed());
        }

        return email;
    }

    private Task<Result<UseCases.Authentication.AccountDto>> Check(
        EmailAddress email,
        string password
    ) => Identity.CheckPasswordAsync(email, password, TestContext.Current.CancellationToken);

    [Fact]
    public async Task ReturnsTheAccountWithItsRolesGivenTheRightPassword()
    {
        var email = await AccountAsync(emailConfirmed: true);

        var result = await Check(email, Password);

        result.ShouldSucceed().Roles.ShouldBe([Role.Admin.Name]);
    }

    [Fact]
    public async Task ReturnsUnauthorizedGivenAWrongPasswordOrAnUnknownEmail()
    {
        var email = await AccountAsync(emailConfirmed: true);

        (await Check(email, "a wrong password")).ShouldFailWith(ErrorType.Unauthorized);
        (await Check(NewEmail(), Password)).ShouldFailWith(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task ReturnsForbiddenForAnUnconfirmedEmailOnlyGivenTheRightPassword()
    {
        var email = await AccountAsync(emailConfirmed: false);

        (await Check(email, "a wrong password")).ShouldFailWith(ErrorType.Unauthorized);
        (await Check(email, Password)).ShouldFailWith(ErrorType.Forbidden);
    }

    [Fact]
    public async Task LocksTheAccountOutAfterFiveFailures()
    {
        var email = await AccountAsync(emailConfirmed: true);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Check(email, "a wrong password");
        }

        (await Check(email, Password)).ShouldFailWith(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task CountsWrongPasswordsOnAnUnconfirmedAccountTowardLockout()
    {
        var email = await AccountAsync(emailConfirmed: false);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Check(email, "a wrong password");
        }

        (await Check(email, Password)).ShouldFailWith(ErrorType.Unauthorized);
    }
}
