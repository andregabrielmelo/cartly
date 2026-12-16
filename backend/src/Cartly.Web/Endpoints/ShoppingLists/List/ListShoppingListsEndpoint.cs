using Cartly.UseCases.Constants;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.UseCases.Sorting;

namespace Cartly.Web.Endpoints.ShoppingLists.List;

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
                + "sorted (most recently changed first by default) and optionally searched by "
                + "name and store; sorting and searching apply before paging.";
            s.Params["page"] =
                $"1-based page index, at most {PaginationConstants.MaxPage} (default 1)";
            s.Params["per_page"] =
                $"Page size 1–{PaginationConstants.MaxPageSize} (default {PaginationConstants.DefaultPageSize})";
            s.Params[PaginationConstants.SortParameter] =
                $"Order: {SortParameter.Describe<ShoppingListSortField>()} (default -updated); lists without a store come last; ties by id";
            s.Params[PaginationConstants.SearchParameter] =
                $"Text the name or store contains, ignoring case and accents (at most {PaginationConstants.MaxSearchLength} characters)";
            s.Responses[200] = "The page of lists";
            s.Responses[400] = "Invalid pagination, sort or search parameters";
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
            new ListShoppingListsQuery(
                request.Page,
                request.PerPage,
                Sort(request.Sort),
                request.Q
            ),
            cancellationToken
        );
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(result.Error.ToProblem());
            return;
        }

        var page = result.GetValue();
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

    // The validator has checked the parameter, so it always parses here.
    private static SortOrder<ShoppingListSortField>? Sort(string? value) =>
        SortParameter.TryParse<ShoppingListSortField>(value, out var order) ? order : null;
}
