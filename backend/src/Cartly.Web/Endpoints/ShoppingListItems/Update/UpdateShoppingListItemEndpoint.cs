using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingListItems.Update;
using Cartly.Web.Endpoints.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingListItems.Update;

public class UpdateShoppingListItemEndpoint(IMediator mediator)
    : Endpoint<UpdateShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Patch("/shopping-lists/{id}/items/{itemId}");

        Summary(s =>
        {
            s.Summary = "Change an item";
            s.Description =
                "Changes only the fields sent; the Clear flags remove the note, quantity or "
                + "unit price, and checked puts the item in the cart or takes it out.";
            s.ExampleRequest = new UpdateShoppingListItemRequest
            {
                UnitPrice = 10.49m,
                Checked = true,
            };
            s.Responses[200] = "The list with the changed item";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list or item, or not yours";
            s.Responses[409] = "The list kept changing at the same time; load it again";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<UpdateShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        UpdateShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new UpdateShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                ShoppingListItemId.From(request.ItemId),
                request.Name is null ? null : ShoppingListItemName.From(request.Name),
                string.IsNullOrWhiteSpace(request.Note)
                    ? null
                    : ShoppingListItemNote.From(request.Note),
                request.ClearNote,
                request.Quantity,
                string.IsNullOrWhiteSpace(request.Unit)
                    ? null
                    : MeasurementUnit.FromName(request.Unit.Trim(), ignoreCase: true),
                request.ClearQuantity,
                request.UnitPrice,
                request.ClearUnitPrice,
                request.Checked
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
