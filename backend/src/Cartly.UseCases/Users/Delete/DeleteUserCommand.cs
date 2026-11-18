using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Users.Delete;

public record DeleteUserCommand(UserId UserId) : ICommand<Result>;
