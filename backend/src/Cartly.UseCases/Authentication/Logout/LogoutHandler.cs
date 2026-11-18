using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Authentication.Logout;

/// <summary>
/// Signs out, which deletes the session cookie. Like any cookie sign-out it doesn't revoke a copy
/// of the cookie; changing the password does (ADR 015).
/// </summary>
public class LogoutHandler(IIdentityService identity) : ICommandHandler<LogoutCommand, Result>
{
    public async ValueTask<Result> Handle(
        LogoutCommand command,
        CancellationToken cancellationToken
    )
    {
        await identity.SignOutAsync();
        return Result.Success();
    }
}
