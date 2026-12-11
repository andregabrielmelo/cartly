using Cartly.UseCases.Constants;
using Cartly.UseCases.ShoppingLists.ListShoppingLists;
using Cartly.UseCases.Sorting;
using Cartly.Web.ResponseShaping;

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
                + "sorted (most recently changed first by default) and optionally searched by "
                + "name and store; sorting and searching apply before paging.";
            s.Params["page"] = "1-based page index (default 1)";
            s.Params["per_page"] =
                $"Page size 1–{PaginationConstants.MaxPageSize} (default {PaginationConstants.DefaultPageSize})";
            s.Params[PaginationConstants.SortParameter] =
                $"Order: {SortParameter.Describe<ShoppingListSortField>()} (default -updated); lists without a store come last; ties by id";
            s.Params[PaginationConstants.SearchParameter] =
                $"Text the name or store contains, ignoring case and accents (at most {PaginationConstants.MaxSearchLength} characters)";
            s.Params[ResponseShapingParameters.Fields] =
                $"Properties to return, comma-separated: {FieldsParameter.Describe<ShoppingListSummaryRecord>()}; id always comes back (default every property)";
            s.Responses[200] = "The page of lists";
            s.Responses[400] = "Invalid pagination, sort, search or fields parameters";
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
            await Send.ResultAsync(result.ToProblem());
            return;
        }

        var page = result.Value;
        HttpContext.SelectFields<ShoppingListSummaryRecord>(request.Fields);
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
