namespace Cartly.UseCases.Users.DeleteUser;

public record DeleteUserCommand(UserId UserId) : ICommand<Result>;
