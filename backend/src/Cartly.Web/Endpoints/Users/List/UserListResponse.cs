namespace Cartly.Web.Endpoints.Users.List;

public record UserListResponse : UseCases.PagedResult<UserRecord>
{
    public UserListResponse(
        IReadOnlyList<UserRecord> items,
        int page,
        int perPage,
        int totalCount,
        int totalPages
    )
        : base(items, page, perPage, totalCount, totalPages) { }
}
