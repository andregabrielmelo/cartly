namespace Cartly.UseCases.Authentication.ResetPassword;

/// <param name="Code">The code from the reset link.</param>
public record ResetPasswordCommand(string Email, string Code, string NewPassword)
    : ICommand<Result>;
