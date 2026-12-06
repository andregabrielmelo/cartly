using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.GetShoppingList;

namespace Cartly.Web.Endpoints.ShoppingLists.GetShoppingList;

public class GetShoppingListEndpoint(IMediator mediator)
    : Endpoint<GetShoppingListRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get("/shopping-lists/{id}");

        Summary(s =>
        {
            s.Summary = "Get a shopping list";
            s.Description =
                "A list with its items and totals. Its version is also the ETag header, to send "
                + "back as If-Match on changes.";
            s.Responses[200] = "The list";
            s.Responses[404] = "No such list, or not yours";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<GetShoppingListRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        GetShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new GetShoppingListQuery(ShoppingListId.From(request.Id)),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
