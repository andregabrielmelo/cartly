using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Constants;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class ListShoppingListsRequest
{
    /// <summary>Active, Completed (the history) or Archived.</summary>
    [BindFrom("status")]
    public string Status { get; init; } = nameof(ShoppingListStatus.Active);

    /// <summary>all (default), mine (lists you own) or shared (lists shared with you).</summary>
    [BindFrom("ownership")]
    public string Ownership { get; init; } = "all";

    [BindFrom("page")]
    public int Page { get; init; } = 1;

    [BindFrom("per_page")]
    public int PerPage { get; init; } = PaginationConstants.DefaultPageSize;
}

public record ShoppingListListResponse : UseCases.PagedResult<ShoppingListSummaryRecord>
{
    public ShoppingListListResponse(
        IReadOnlyList<ShoppingListSummaryRecord> items,
        int page,
        int perPage,
        int totalCount,
        int totalPages
    )
        : base(items, page, perPage, totalCount, totalPages) { }
}

public class ListEndpoint(IMediator mediator)
    : Endpoint<ListShoppingListsRequest, ShoppingListListResponse>
{
    public override void Configure()
    {
        Get("/lists");

        Summary(s =>
        {
            s.Summary = "List your shopping lists";
            s.Description =
                "A page of the lists you own or that are shared with you, in one status, with "
                + "their totals. Completed lists are the history, newest trip first; the others "
                + "are sorted by their last change.";
            s.Params["status"] = "Active (default), Completed or Archived";
            s.Params["ownership"] = "all (default), mine or shared";
            s.Params["page"] = "1-based page index (default 1)";
            s.Params["per_page"] =
                $"Page size 1–{PaginationConstants.MaxPageSize} (default {PaginationConstants.DefaultPageSize})";
            s.Responses[200] = "The page of lists";
            s.Responses[400] = "Invalid status or pagination parameters";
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
                ShoppingListRules.ParseEnum<ShoppingListStatus>(request.Status)!.Value,
                Enum.Parse<ListOwnership>(request.Ownership, ignoreCase: true),
                request.Page,
                request.PerPage
            ),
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

public sealed class ListShoppingListsValidator : Validator<ListShoppingListsRequest>
{
    public ListShoppingListsValidator()
    {
        RuleFor(x => x.Status).NotEmpty().OneOfEnum<ListShoppingListsRequest, ShoppingListStatus>();
        RuleFor(x => x.Ownership)
            .Must(value =>
                Enum.TryParse<ListOwnership>(value, ignoreCase: true, out var parsed)
                && Enum.IsDefined(parsed)
            )
            .WithMessage("ownership must be all, mine or shared");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be >= 1");
        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");
    }
}
