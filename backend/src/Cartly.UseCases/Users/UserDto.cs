using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Users;

public record UserDto(UserId Id, UserName Name, PhoneNumber? PhoneNumber)
{
    public static UserDto From(UserId userId, UserName userName, PhoneNumber? phoneNumber = null)
    {
        return new UserDto(userId, userName, phoneNumber);
    }
}
