using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication.ResendConfirmation;

public record ResendConfirmationCommand(EmailAddress Email) : ICommand<Result>;
