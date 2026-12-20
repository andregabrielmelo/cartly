namespace Cartly.UseCases.Authentication.ResetPassword;

/// <summary>Sets a new password with the code from a password reset email.</summary>
/// <param name="Code">The code from the reset link.</param>
public record ResetPasswordCommand(string Email, string Code, string NewPassword)
    : ICommand<Result>;
