namespace Cartly.UseCases.Authentication.CreateToken;

/// <summary>
/// Exchanges a password for a bearer token, for clients that can't hold the session cookie
/// (ADR 018).
/// </summary>
public record CreateTokenCommand(string Email, string Password) : ICommand<Result<AccessToken>>;
