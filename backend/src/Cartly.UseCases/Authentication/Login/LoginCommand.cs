namespace Cartly.UseCases.Authentication.Login;

/// <summary>Signs in with a password; on success, Identity sets the session cookie.</summary>
public record LoginCommand(string Email, string Password) : ICommand<Result>;
