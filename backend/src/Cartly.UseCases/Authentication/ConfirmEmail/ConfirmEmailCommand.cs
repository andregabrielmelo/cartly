using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.Authentication.ConfirmEmail;

/// <param name="Code">The code from the confirmation link.</param>
public record ConfirmEmailCommand(UserId UserId, string Code) : ICommand<Result>;
