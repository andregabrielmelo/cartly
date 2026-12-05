using Cartly.UseCases.Constants;

namespace Cartly.Web.Endpoints.Users.ListUsers;

public sealed class ListUsersRequest
{
    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;
}
