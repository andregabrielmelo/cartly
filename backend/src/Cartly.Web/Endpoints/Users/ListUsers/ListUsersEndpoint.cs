using Cartly.UseCases.Authorization;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Sorting;
using Cartly.UseCases.Users.ListUsers;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.Users.ListUsers;

public class ListUsersEndpoint(IMediator mediator)
    : Endpoint<ListUsersRequest, UserListResponse, ListUsersMapper>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get("/users");
        Permissions(Permission.UsersRead);

        Summary(s =>
        {
            s.Summary = "List users with pagination";
            s.Description =
                "Retrieves a paginated list of all users, sorted (by id by default) and optionally "
                + "searched by name. Supports GitHub-style pagination with 1-based page indexing "
                + "and configurable page size; sorting and searching apply before paging.";
            s.ExampleRequest = new ListUsersRequest { Page = 1, PerPage = 10 };
            s.ResponseExamples[200] = new UserListResponse(
                [new(1, "Sample User 1", null), new(2, "Sample User 2", null)],
                1,
                10,
                2,
                1
            );

            s.Params["page"] = "1-based page index (default 1)";
            s.Params["per_page"] =
                $"Page size 1–{PaginationConstants.MaxPageSize} (default {PaginationConstants.DefaultPageSize})";
            s.Params[PaginationConstants.SortParameter] =
                $"Order: {SortParameter.Describe<UserSortField>()} (default id); ties by id";
            s.Params[PaginationConstants.SearchParameter] =
                $"Text the name contains, ignoring case and accents (at most {PaginationConstants.MaxSearchLength} characters)";
            s.Params[ResponseShapingParameters.Fields] =
                $"Properties to return, comma-separated: {FieldsParameter.Describe<UserRecord>()}; id always comes back (default every property)";

            s.Responses[200] = "Paginated list of users returned successfully";
            s.Responses[403] = $"Requires the {Permission.UsersRead.Value} permission";
            s.Responses[400] = "Invalid pagination, sort, search or fields parameters";
        });

        Tags("Users");

        Description(builder =>
            builder
                .Accepts<ListUsersRequest>()
                .Produces<UserListResponse>(200, "application/json")
                .ProducesProblem(400)
        );
    }

    public override async Task HandleAsync(
        ListUsersRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await _mediator.Send(
            new ListUsersQuery(request.Page, request.PerPage, Sort(request.Sort), request.Q),
            cancellationToken
        );
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(result.ToProblem());
            return;
        }

        var pagedResult = result.Value;
        HttpContext.SelectFields<UserRecord>(request.Fields);

        HttpContext.AddPaginationLinks(
            pagedResult.Page,
            pagedResult.PerPage,
            pagedResult.TotalPages
        );

        var response = Map.FromEntity(pagedResult);
        await Send.OkAsync(response, cancellationToken);
    }

    // The validator has checked the parameter, so it always parses here.
    private static SortOrder<UserSortField>? Sort(string? value) =>
        SortParameter.TryParse<UserSortField>(value, out var order) ? order : null;
}
