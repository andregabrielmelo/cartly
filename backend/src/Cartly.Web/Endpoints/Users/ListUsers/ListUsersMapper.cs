using Cartly.UseCases.Users;

namespace Cartly.Web.Endpoints.Users.ListUsers;

public sealed class ListUsersMapper
    : Mapper<ListUsersRequest, UserListResponse, UseCases.PagedResult<UserDto>>
{
    public override UserListResponse FromEntity(UseCases.PagedResult<UserDto> e)
    {
        var items = e
            .Items.Select(p => new UserRecord(p.Id.Value, p.Name.Value, p.PhoneNumber?.ToString()))
            .ToList();

        return new UserListResponse(items, e.Page, e.PerPage, e.TotalCount, e.TotalPages);
    }
}
