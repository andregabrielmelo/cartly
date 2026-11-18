using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication.ForgotPassword;

public record ForgotPasswordCommand(EmailAddress Email) : ICommand<Result>;
