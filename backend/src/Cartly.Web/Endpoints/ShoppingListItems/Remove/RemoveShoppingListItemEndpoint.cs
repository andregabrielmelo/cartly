using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingListItems.Remove;
using Cartly.Web.Endpoints.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingListItems.Remove;

public class RemoveShoppingListItemEndpoint(IMediator mediator)
    : Endpoint<RemoveShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/shopping-lists/{id}/items/{itemId}");

        Summary(s =>
        {
            s.Summary = "Remove an item";
            s.Description =
                "Removes an item from the list. Removing one that's already gone succeeds.";
            s.Responses[200] = "The list without the item";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list kept changing at the same time; load it again";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<RemoveShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        RemoveShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new RemoveShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                ShoppingListItemId.From(request.ItemId)
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
