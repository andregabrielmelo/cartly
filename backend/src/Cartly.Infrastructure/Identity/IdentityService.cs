using System.Globalization;
using System.Text;
using Ardalis.GuardClauses;
using Ardalis.Result;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Errors;
using Cartly.Core.ValueObjects;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Email;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Cartly.Infrastructure.Identity;

/// <summary>
/// <see cref="IIdentityService"/> over ASP.NET Core Identity: <see cref="UserManager{TUser}"/> for
/// accounts, codes, passwords and roles, and <see cref="SignInManager{TUser}"/> for password checks
/// with lockout and for the session cookie (ADR 015). Codes travel Base64Url-encoded in the links
/// of the account emails it sends through Identity's <see cref="IEmailSender{TUser}"/>, as its own API
/// endpoints do.
/// </summary>
public sealed class IdentityService(
    ApplicationDatabaseContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IEmailSender<ApplicationUser> accountEmails,
    IOptions<WebAppSettings> webApp
) : IIdentityService
{
    private readonly ApplicationDatabaseContext _db = db;
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly IEmailSender<ApplicationUser> _accountEmails = accountEmails;
    private readonly IOptions<WebAppSettings> _webApp = webApp;

    public async Task<Result<UserId>> CreateUserAsync(
        UserName name,
        EmailAddress email,
        string password,
        CancellationToken cancellationToken
    )
    {
        // The account carries its profile: Identity validates it first (a taken email, the
        // password rules), then its store adds both and saves them in one SaveChanges, so a
        // refused account leaves no profile behind.
        var profile = User.Create(name);
        var account = new ApplicationUser
        {
            ProfileId = profile.Id,
            Profile = profile,
            // The email is the user name, as Identity's own endpoints do; its unique index
            // stops two concurrent registrations with one address.
            UserName = email.Value,
            Email = email.Value,
        };

        try
        {
            var created = await _userManager.CreateAsync(account, password);
            return created.Succeeded ? profile.Id : created.ToApplicationResult();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException
                    is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            )
        {
            // Another registration with this email won the race. Nothing was saved; stop
            // tracking both, so a later save in this scope doesn't try them again.
            _db.Entry(account).State = EntityState.Detached;
            _db.Entry(profile).State = EntityState.Detached;
            return UserErrors.EmailNotUnique;
        }
    }

    public async Task<Result> AddToRolesAsync(
        UserId userId,
        IEnumerable<Role> roles,
        CancellationToken cancellationToken
    )
    {
        var roleList = roles.ToList();
        if (roleList.Distinct().Count() != roleList.Count)
        {
            return Result.Error("Duplicate roles are not allowed.");
        }

        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return Result.NotFound();
        }

        var current = await _userManager.GetRolesAsync(account);
        var missingRoles = roleList.Select(role => role.Name).Except(current).ToList();
        if (missingRoles.Count == 0)
        {
            return Result.Success();
        }

        var added = await _userManager.AddToRolesAsync(account, missingRoles);
        return added.ToApplicationResult();
    }

    public async Task<Result<AccountDto>> CheckPasswordAsync(
        EmailAddress email,
        string password,
        CancellationToken cancellationToken
    )
    {
        var account = await _userManager.FindByEmailAsync(email.Value);
        if (account is null)
        {
            return Result.Unauthorized();
        }

        var signIn = await _signInManager.CheckPasswordSignInAsync(
            account,
            password,
            lockoutOnFailure: true
        );
        if (signIn.Succeeded)
        {
            var roles = await _userManager.GetRolesAsync(account);
            return new AccountDto(
                account.ProfileId,
                new EmailAddress(account.Email!),
                account.EmailConfirmed,
                roles.Order(StringComparer.Ordinal).ToList()
            );
        }

        if (signIn.IsNotAllowed)
        {
            // Identity says "not allowed" (unconfirmed) before it checks the password. Say so
            // only to someone who knows the password, and count a wrong one toward lockout.
            if (await _userManager.IsLockedOutAsync(account))
            {
                return Result.Unauthorized();
            }

            if (!await _userManager.CheckPasswordAsync(account, password))
            {
                await _userManager.AccessFailedAsync(account);
                return Result.Unauthorized();
            }

            return Result.Forbidden("Confirm your email address before signing in.");
        }

        // A wrong password or a locked-out account: the same answer for both.
        return Result.Unauthorized();
    }

    public async Task SignInAsync(UserId userId, CancellationToken cancellationToken)
    {
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        await _signInManager.SignInAsync(
            Guard.Against.NotFound(userId, account),
            isPersistent: true
        );
    }

    public async Task RefreshSignInAsync(UserId userId, CancellationToken cancellationToken)
    {
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        await _signInManager.RefreshSignInAsync(Guard.Against.NotFound(userId, account));
    }

    public Task SignOutAsync() => _signInManager.SignOutAsync();

    public async Task<AccountDto?> GetUserAsync(UserId userId, CancellationToken cancellationToken)
    {
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(account);
        return new AccountDto(
            account.ProfileId,
            new EmailAddress(account.Email!),
            account.EmailConfirmed,
            roles.Order(StringComparer.Ordinal).ToList()
        );
    }

    public async Task SendEmailConfirmationAsync(UserId userId, CancellationToken cancellationToken)
    {
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        await SendEmailConfirmationAsync(account);
    }

    // TODO: I think it should only work by passing userId instead of e-mail
    public async Task SendEmailConfirmationAsync(
        EmailAddress email,
        CancellationToken cancellationToken
    ) => await SendEmailConfirmationAsync(await _userManager.FindByEmailAsync(email.Value));

    public async Task<Result> ConfirmEmailAsync(
        UserId userId,
        string code,
        CancellationToken cancellationToken
    )
    {
        byte[] codeBytes;
        try
        {
            codeBytes = WebEncoders.Base64UrlDecode(code);
        }
        catch (FormatException)
        {
            return AccountErrors.InvalidCodeResult;
        }

        if (codeBytes is null)
        {
            return AccountErrors.InvalidCodeResult;
        }

        var token = Encoding.UTF8.GetString(codeBytes);
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return AccountErrors.InvalidCodeResult;
        }

        var confirmed = await _userManager.ConfirmEmailAsync(account, token);
        return confirmed.Succeeded ? Result.Success() : AccountErrors.InvalidCodeResult;
    }

    public async Task SendPasswordResetAsync(
        EmailAddress email,
        CancellationToken cancellationToken
    )
    {
        var account = await _userManager.FindByEmailAsync(email.Value);
        if (account is null || !account.EmailConfirmed)
        {
            return;
        }

        var passwordResetToken = await _userManager.GeneratePasswordResetTokenAsync(account);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(passwordResetToken));

        var link = QueryHelpers.AddQueryString(
            _webApp.Value.Link("/auth/reset-password"),
            new Dictionary<string, string?> { ["email"] = account.Email, ["code"] = code }
        );

        await _accountEmails.SendPasswordResetLinkAsync(account, account.Email!, link);
    }

    public async Task<Result> ResetPasswordAsync(
        EmailAddress email,
        string code,
        string newPassword,
        CancellationToken cancellationToken
    )
    {
        byte[] codeBytes;
        try
        {
            codeBytes = WebEncoders.Base64UrlDecode(code);
        }
        catch (FormatException)
        {
            return AccountErrors.InvalidCodeResult;
        }

        if (codeBytes is null)
        {
            return AccountErrors.InvalidCodeResult;
        }

        var token = Encoding.UTF8.GetString(codeBytes);
        var account = await _userManager.FindByEmailAsync(email.Value);
        if (account is null)
        {
            return AccountErrors.InvalidCodeResult;
        }

        var reset = await _userManager.ResetPasswordAsync(account, token, newPassword);
        if (!reset.Succeeded)
        {
            return reset.ToApplicationResult();
        }

        // Whoever can read the account's email may sign in again at once.
        await _userManager.ResetAccessFailedCountAsync(account);
        await _userManager.SetLockoutEndDateAsync(account, null);
        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(
        UserId userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken
    )
    {
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return Result.NotFound();
        }

        var changed = await _userManager.ChangePasswordAsync(account, currentPassword, newPassword);
        return changed.ToApplicationResult();
    }

    private async Task SendEmailConfirmationAsync(ApplicationUser? account)
    {
        if (account is null || account.EmailConfirmed)
        {
            return;
        }

        var emailConfirmationToken = await _userManager.GenerateEmailConfirmationTokenAsync(
            account
        );
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(emailConfirmationToken));

        var link = QueryHelpers.AddQueryString(
            _webApp.Value.Link("/auth/confirm-email"),
            new Dictionary<string, string?>
            {
                ["userId"] = account.ProfileId.Value.ToString(CultureInfo.InvariantCulture),
                ["code"] = code,
            }
        );

        await _accountEmails.SendConfirmationLinkAsync(account, account.Email!, link);
    }
}
