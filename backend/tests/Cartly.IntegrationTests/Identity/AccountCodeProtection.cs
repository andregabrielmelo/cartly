using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Cartly.IntegrationTests.Identity;

/// <summary>
/// How confirmation and reset codes are protected: the Data Protection keys live in Postgres, so a
/// code stays valid for another instance or after a restart, and reset codes have a short life.
/// </summary>
public class AccountCodeProtection(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    [Fact]
    public async Task KeepsTheKeyRingInPostgres()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail();
        var created = await Services
            .GetRequiredService<IIdentityService>()
            .CreateUserAsync(
                UserName.From("Ada"),
                email,
                "correct horse battery staple",
                cancellationToken
            );

        await Services
            .GetRequiredService<IIdentityService>()
            .SendEmailConfirmationAsync(created.ShouldSucceed(), cancellationToken);

        (await DbContext.DataProtectionKeys.CountAsync(cancellationToken)).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task AcceptsACodeMadeByAnotherServiceProviderOnTheSameDatabase()
    {
        // Another instance: its own services, the same database and so the same key ring.
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail();
        var identity = Services.GetRequiredService<IIdentityService>();
        var created = await identity.CreateUserAsync(
            UserName.From("Ada"),
            email,
            "correct horse battery staple",
            cancellationToken
        );
        await identity.SendEmailConfirmationAsync(created.ShouldSucceed(), cancellationToken);
        var code = QueryHelpers
            .ParseQuery(Emails.LastLinkTo(email.Value).Fragment.TrimStart('#'))["code"]
            .ToString();

        await using var otherInstance = await PostgresDatabaseFixture.ServicesForAsync(
            DbContext.Database.GetConnectionString()!,
            Emails
        );
        using var scope = otherInstance.CreateScope();
        var confirmed = await scope
            .ServiceProvider.GetRequiredService<IIdentityService>()
            .ConfirmEmailAsync(created.ShouldSucceed(), code, cancellationToken);

        confirmed.ShouldSucceed();
    }

    [Fact]
    public void GivesConfirmationAndResetCodesIdentitysDefaultDay()
    {
        var identity = Services.GetRequiredService<IOptions<IdentityOptions>>().Value;
        var codes = Services
            .GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>()
            .Value;

        identity.Tokens.PasswordResetTokenProvider.ShouldBe(TokenOptions.DefaultProvider);
        identity.Tokens.EmailConfirmationTokenProvider.ShouldBe(TokenOptions.DefaultProvider);
        codes.TokenLifespan.ShouldBe(TimeSpan.FromDays(1));
    }
}
