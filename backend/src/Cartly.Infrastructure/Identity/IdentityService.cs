using System.Text;
using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Interfaces;
using Cartly.Core.ValueObjects;
using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Email.Templates.EmailConfirmation;
using Cartly.Infrastructure.Email.Templates.PasswordReset;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace Cartly.Infrastructure.Identity;

/// <summary>
/// <see cref="IIdentityService"/> over ASP.NET Core Identity: <see cref="UserManager{TUser}"/> for
/// accounts, codes, passwords and roles, and <see cref="SignInManager{TUser}"/> for password checks
/// with lockout and for the session cookie (ADR 015). Codes travel Base64Url-encoded in the
/// fragment of the links in the account emails it sends through <see cref="IEmailSender"/>
/// (<c>/auth/confirm-email#userId=…&amp;code=…</c>, built by the email's template), so they never
/// reach a server's access log.
/// </summary>
public sealed class IdentityService(
    ApplicationDatabaseContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IEmailSender emails
) : IIdentityService
{
    private readonly ApplicationDatabaseContext _db = db;
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly IEmailSender _emails = emails;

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
            UserName = email.Address,
            Email = email.Address,
        };

        try
        {
            var created = await _userManager.CreateAsync(account, password);
            return created.Succeeded ? profile.Id : created.ToError();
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

    public async Task<Result<UserId>> CreateGuestAsync(
        UserName name,
        CancellationToken cancellationToken
    )
    {
        // The account and its role save separately in Identity, so they share a transaction: a
        // guest outside the Guest role would never be cleaned up. It runs inside the retrying
        // execution strategy, which a transaction of our own needs.
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async Task<Result<UserId>> () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(
                cancellationToken
            );
            var profile = User.Create(name);
            var email = $"{Guid.CreateVersion7():N}@{GuestConstants.EmailDomain}";
            var account = new ApplicationUser
            {
                ProfileId = profile.Id,
                Profile = profile,
                UserName = email,
                Email = email,
                // Nothing is ever sent to it, and with no password nobody can sign in with it.
                EmailConfirmed = true,
            };

            var created = await _userManager.CreateAsync(account);
            if (!created.Succeeded)
            {
                return created.ToError();
            }
            var inRole = await _userManager.AddToRoleAsync(account, Role.Guest.Name);
            if (!inRole.Succeeded)
            {
                return inRole.ToError();
            }

            await transaction.CommitAsync(cancellationToken);
            return profile.Id;
        });
    }

    public async Task<IReadOnlyList<UserId>> ListUserIdsInRoleAsync(
        Role role,
        CancellationToken cancellationToken
    ) =>
        await _db
            .UserRoles.Where(userRole => userRole.RoleId == role.Value)
            .Join(
                _db.Users,
                userRole => userRole.UserId,
                account => account.Id,
                (_, account) => account.ProfileId
            )
            .ToListAsync(cancellationToken);

    public async Task<Result> AddToRolesAsync(
        UserId userId,
        IEnumerable<Role> roles,
        CancellationToken cancellationToken
    )
    {
        var roleList = roles.ToList();
        if (roleList.Distinct().Count() != roleList.Count)
        {
            return AccountErrors.IdentityFailed(["Duplicate roles are not allowed."]);
        }

        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return UserErrors.NotFound;
        }

        var current = await _userManager.GetRolesAsync(account);
        var missingRoles = roleList.Select(role => role.Name).Except(current).ToList();
        if (missingRoles.Count == 0)
        {
            return Result.Success;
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
        var account = await _userManager.FindByEmailAsync(email.Address);
        if (account is null)
        {
            return AccountErrors.WrongCredentials;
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
                EmailAddress.Create(account.Email!),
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
                return AccountErrors.WrongCredentials;
            }

            if (!await _userManager.CheckPasswordAsync(account, password))
            {
                await _userManager.AccessFailedAsync(account);
                return AccountErrors.WrongCredentials;
            }

            return AccountErrors.EmailNotConfirmed;
        }

        // A wrong password or a locked-out account: the same answer for both.
        return AccountErrors.WrongCredentials;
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
            EmailAddress.Create(account.Email!),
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
        await SendEmailConfirmationAsync(account, cancellationToken);
    }

    // TODO: I think it should only work by passing userId instead of e-mail
    public async Task SendEmailConfirmationAsync(
        EmailAddress email,
        CancellationToken cancellationToken
    ) =>
        await SendEmailConfirmationAsync(
            await _userManager.FindByEmailAsync(email.Address),
            cancellationToken
        );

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
            return AccountErrors.InvalidCode;
        }

        if (codeBytes is null)
        {
            return AccountErrors.InvalidCode;
        }

        var token = Encoding.UTF8.GetString(codeBytes);
        var account = await _userManager.Users.SingleOrDefaultAsync(
            candidate => candidate.ProfileId == userId,
            cancellationToken
        );
        if (account is null)
        {
            return AccountErrors.InvalidCode;
        }

        var confirmed = await _userManager.ConfirmEmailAsync(account, token);
        return confirmed.Succeeded ? Result.Success : AccountErrors.InvalidCode;
    }

    public async Task SendPasswordResetAsync(
        EmailAddress email,
        CancellationToken cancellationToken
    )
    {
        var account = await _userManager.FindByEmailAsync(email.Address);
        if (account is null || !account.EmailConfirmed)
        {
            return;
        }

        var passwordResetToken = await _userManager.GeneratePasswordResetTokenAsync(account);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(passwordResetToken));

        await _emails.SendAsync(new PasswordResetEmail(account.Email!, code), cancellationToken);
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
            return AccountErrors.InvalidCode;
        }

        if (codeBytes is null)
        {
            return AccountErrors.InvalidCode;
        }

        var token = Encoding.UTF8.GetString(codeBytes);
        var account = await _userManager.FindByEmailAsync(email.Address);
        if (account is null)
        {
            return AccountErrors.InvalidCode;
        }

        var reset = await _userManager.ResetPasswordAsync(account, token, newPassword);
        if (!reset.Succeeded)
        {
            return reset.ToApplicationResult();
        }

        // Whoever can read the account's email may sign in again at once.
        await _userManager.ResetAccessFailedCountAsync(account);
        await _userManager.SetLockoutEndDateAsync(account, null);
        return Result.Success;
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
            return UserErrors.NotFound;
        }

        var changed = await _userManager.ChangePasswordAsync(account, currentPassword, newPassword);
        return changed.ToApplicationResult();
    }

    private async Task SendEmailConfirmationAsync(
        ApplicationUser? account,
        CancellationToken cancellationToken
    )
    {
        if (account is null || account.EmailConfirmed)
        {
            return;
        }

        var emailConfirmationToken = await _userManager.GenerateEmailConfirmationTokenAsync(
            account
        );
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(emailConfirmationToken));

        await _emails.SendAsync(
            new EmailConfirmationEmail(account.Email!, account.ProfileId, code),
            cancellationToken
        );
    }
}
