using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Duplicate;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class DuplicateShoppingListRequest
{
    public Guid Id { get; set; }
}

public class DuplicateEndpoint(IMediator mediator)
    : Endpoint<
        DuplicateShoppingListRequest,
        Results<Created<ShoppingListRecord>, ProblemHttpResult>
    >
{
    public override void Configure()
    {
        Post("/lists/{id}/duplicate");

        Summary(s =>
        {
            s.Summary = "Shop a list again";
            s.Description =
                "Creates a new active list of yours with the same name, store, currency, budget "
                + "and items, every item to buy again.";
            s.Responses[201] = "The new list";
            s.Responses[404] = "No such list, or not yours";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<DuplicateShoppingListRequest>()
                .Produces<ShoppingListRecord>(201, "application/json")
                .ProducesProblem(404)
        );
    }

    public override async Task<
        Results<Created<ShoppingListRecord>, ProblemHttpResult>
    > ExecuteAsync(DuplicateShoppingListRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new DuplicateShoppingListCommand(ShoppingListId.From(request.Id)),
            cancellationToken
        );
        if (result.IsSuccess)
        {
            HttpContext.Response.SetETag(result.Value.Version);
        }
        return result.ToCreatedResult(list => $"/lists/{list.Id.Value}", ShoppingListRecord.From);
    }
}

public sealed class DuplicateShoppingListValidator : Validator<DuplicateShoppingListRequest>
{
    public DuplicateShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
