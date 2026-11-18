using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Users;

public record UserDto(UserId Id, UserName Name, PhoneNumber? PhoneNumber);
