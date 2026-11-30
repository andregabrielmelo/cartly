using Cartly.UseCases.Users;

namespace Cartly.Web.Endpoints.Users;

public record UserRecord(int Id, string Name, string? PhoneNumber)
{
    public static UserRecord From(UserDto userDto)
    {
        return new UserRecord(
            userDto.Id.Value,
            userDto.Name.Value,
            userDto.PhoneNumber?.ToString()
        );
    }
};
