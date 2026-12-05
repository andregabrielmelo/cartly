using Cartly.UseCases.Users;

namespace Cartly.Web.Endpoints.Users.GetUser;

public sealed class GetUserByIdMapper : Mapper<GetUserByIdRequest, UserRecord, UserDto>
{
    public override UserRecord FromEntity(UserDto e) =>
        new(e.Id.Value, e.Name.Value, e.PhoneNumber?.ToString());
}
