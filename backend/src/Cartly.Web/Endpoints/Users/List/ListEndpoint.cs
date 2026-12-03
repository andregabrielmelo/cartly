using Cartly.UseCases.Authorization;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Users.List;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Users.List;

public class ListEndpoint(IMediator mediator)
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
                "Retrieves a paginated list of all users. Supports GitHub-style pagination with 1-based page indexing and configurable page size.";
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

            s.Responses[200] = "Paginated list of users returned successfully";
            s.Responses[403] = $"Requires the {Permission.UsersRead.Value} permission";
            s.Responses[400] = "Invalid pagination parameters";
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
            new ListUsersQuery(request.Page, request.PerPage),
            cancellationToken
        );
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(result.ToProblem());
            return;
        }

        var pagedResult = result.Value;

        HttpContext.AddPaginationLinks(
            pagedResult.Page,
            pagedResult.PerPage,
            pagedResult.TotalPages
        );

        var response = Map.FromEntity(pagedResult);
        await Send.OkAsync(response, cancellationToken);
    }
}
