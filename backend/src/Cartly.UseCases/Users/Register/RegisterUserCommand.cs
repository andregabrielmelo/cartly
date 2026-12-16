namespace Cartly.UseCases.Users.Register;

/// <summary>Creates an account; it can sign in once its email is confirmed.</summary>
public record RegisterUserCommand(UserName Name, string Email, string Password)
    : ICommand<Result<UserId>>;
