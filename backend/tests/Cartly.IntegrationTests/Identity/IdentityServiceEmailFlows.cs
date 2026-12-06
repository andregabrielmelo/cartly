using System.Globalization;
using Ardalis.Result;
using Cartly.Infrastructure.Identity;
using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace Cartly.IntegrationTests.Identity;

public class IdentityServiceEmailFlows(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private const string Password = "correct horse battery staple";
    private const string NewPassword = "an entirely new passphrase";

    private IIdentityService Identity => Services.GetRequiredService<IIdentityService>();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The account's security stamp, which Identity's cookie validator compares.</summary>
    private async Task<string?> StampAsync(UserId id)
    {
        var users = Services.GetRequiredService<UserManager<ApplicationUser>>();
        var account = await users
            .Users.AsNoTracking()
            .SingleAsync(user => user.ProfileId == id, Cancellation);
        return account.SecurityStamp;
    }

    private async Task<(UserId Id, EmailAddress Email)> AccountAsync(bool emailConfirmed)
    {
        var email = NewEmail();
        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            email,
            Password,
            Cancellation
        );
        created.IsSuccess.ShouldBeTrue();
        if (emailConfirmed)
        {
            await ConfirmEmailAsync(created.Value);
        }

        return (created.Value, email);
    }

    private Dictionary<string, string> LastLinkParams(EmailAddress email) =>
        QueryHelpers
            .ParseQuery(Emails.LastLinkTo(email.Value).Fragment.TrimStart('#'))
            .ToDictionary(part => part.Key, part => part.Value.ToString());

    [Fact]
    public async Task ConfirmsTheEmailWithTheCodeFromTheLink()
    {
        var (id, email) = await AccountAsync(emailConfirmed: false);

        await Identity.SendEmailConfirmationAsync(id, Cancellation);
        var link = Emails.LastLinkTo(email.Value);
        var query = LastLinkParams(email);

        link.AbsolutePath.ShouldBe("/auth/confirm-email");
        query["userId"].ShouldBe(id.Value.ToString(CultureInfo.InvariantCulture));
        (
            await Identity.ConfirmEmailAsync(id, query["code"], Cancellation)
        ).IsSuccess.ShouldBeTrue();
        (await Identity.GetUserAsync(id, Cancellation))!.EmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task RejectsAWrongConfirmationCode()
    {
        var (id, _) = await AccountAsync(emailConfirmed: false);

        var result = await Identity.ConfirmEmailAsync(id, "bm90LWEtY29kZQ", Cancellation);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.Single().ErrorCode.ShouldBe(AccountErrors.InvalidCode);
    }

    [Fact]
    public async Task SendsNoConfirmationToAnAccountAlreadyConfirmed()
    {
        var (id, email) = await AccountAsync(emailConfirmed: true);

        await Identity.SendEmailConfirmationAsync(id, Cancellation);

        Emails.Sent.ShouldNotContain(sent => sent.To == email.Value);
    }

    [Fact]
    public async Task ResetsThePasswordWithTheCodeFromTheLinkAndChangesTheStamp()
    {
        var (id, email) = await AccountAsync(emailConfirmed: true);
        var stampBefore = await StampAsync(id);

        await Identity.SendPasswordResetAsync(email, Cancellation);
        var query = LastLinkParams(email);
        var reset = await Identity.ResetPasswordAsync(
            email,
            query["code"],
            NewPassword,
            Cancellation
        );

        reset.IsSuccess.ShouldBeTrue();
        query["email"].ShouldBe(email.Value);
        (await StampAsync(id)).ShouldNotBe(stampBefore);
        (
            await Identity.CheckPasswordAsync(email, NewPassword, Cancellation)
        ).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task SendsNoResetLinkToAnUnknownOrUnconfirmedEmail()
    {
        var (_, unconfirmed) = await AccountAsync(emailConfirmed: false);
        var unknown = NewEmail();

        await Identity.SendPasswordResetAsync(unconfirmed, Cancellation);
        await Identity.SendPasswordResetAsync(unknown, Cancellation);

        Emails.Sent.ShouldNotContain(sent =>
            sent.To == unconfirmed.Value || sent.To == unknown.Value
        );
    }

    [Fact]
    public async Task ChangesThePasswordOnlyGivenTheCurrentOne()
    {
        var (id, email) = await AccountAsync(emailConfirmed: true);
        var stampBefore = await StampAsync(id);

        var wrong = await Identity.ChangePasswordAsync(
            id,
            "not my password",
            NewPassword,
            Cancellation
        );
        var changed = await Identity.ChangePasswordAsync(id, Password, NewPassword, Cancellation);

        wrong.Status.ShouldBe(ResultStatus.Invalid);
        changed.IsSuccess.ShouldBeTrue();
        (await StampAsync(id)).ShouldNotBe(stampBefore);
        (
            await Identity.CheckPasswordAsync(email, NewPassword, Cancellation)
        ).IsSuccess.ShouldBeTrue();
    }
}
