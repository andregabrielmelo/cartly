using Cartly.UseCases.Constants;
using Cartly.UseCases.ShoppingLists.ListShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public class ListShoppingListsEndpoint(IMediator mediator)
    : Endpoint<ListShoppingListsRequest, ShoppingListListResponse>
{
    public override void Configure()
    {
        Get("/shopping-lists");

        Summary(s =>
        {
            s.Summary = "List your shopping lists";
            s.Description =
                "A page of the lists you own or that are shared with you, with their totals, "
                + "most recently changed first.";
            s.Params["page"] = "1-based page index (default 1)";
            s.Params["per_page"] =
                $"Page size 1–{PaginationConstants.MaxPageSize} (default {PaginationConstants.DefaultPageSize})";
            s.Responses[200] = "The page of lists";
            s.Responses[400] = "Invalid pagination parameters";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<ListShoppingListsRequest>()
                .Produces<ShoppingListListResponse>(200, "application/json")
                .ProducesProblem(400)
        );
    }

    public override async Task HandleAsync(
        ListShoppingListsRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ListShoppingListsQuery(request.Page, request.PerPage),
            cancellationToken
        );
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(result.ToProblem());
            return;
        }

        var page = result.Value;
        HttpContext.AddPaginationLinks(page.Page, page.PerPage, page.TotalPages);
        await Send.OkAsync(
            new ShoppingListListResponse(
                [.. page.Items.Select(ShoppingListSummaryRecord.From)],
                page.Page,
                page.PerPage,
                page.TotalCount,
                page.TotalPages
            ),
            cancellationToken
        );
    }
}
