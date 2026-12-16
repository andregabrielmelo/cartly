namespace Cartly.UseCases.Authentication.ResendConfirmation;

public record ResendConfirmationCommand(string Email) : ICommand<Result>;
