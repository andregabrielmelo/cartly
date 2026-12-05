using Cartly.UseCases.Users;

namespace Cartly.Web.Endpoints.Users.UpdateUser;

public sealed class UpdateUserMapper : Mapper<UpdateUserRequest, UpdateUserResponse, UserDto>
{
    public override UpdateUserResponse FromEntity(UserDto e) =>
        new(new UserRecord(e.Id.Value, e.Name.Value, e.PhoneNumber?.ToString()));
}
