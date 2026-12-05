using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Users.RegisterUser;

/// <summary>Creates an account; it can sign in once its email is confirmed.</summary>
public record RegisterUserCommand(UserName Name, EmailAddress Email, string Password)
    : ICommand<Result<UserId>>;
