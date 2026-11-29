using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists.Items.Add;

namespace Cartly.Web.Endpoints.ShoppingLists.AddItem;

public class AddItemEndpoint(IMediator mediator)
    : Endpoint<AddShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/shopping-lists/{id}/items");

        Summary(s =>
        {
            s.Summary = "Add an item";
            s.Description = "Adds an item at the end of the list, and returns the list.";
            s.ExampleRequest = new AddShoppingListItemRequest
            {
                Name = "Apples",
                Quantity = 1.5m,
                Unit = "Kilogram",
                PriceAmount = 9.99m,
                PriceBasis = "PerUnit",
            };
            s.Responses[200] = "The list with the item";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list is full";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<AddShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        AddShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new AddShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                request.ItemId is not null ? ShoppingListItemId.From(request.ItemId.Value) : null,
                ShoppingListItemName.From(request.Name),
                string.IsNullOrWhiteSpace(request.Note)
                    ? null
                    : ShoppingListItemNote.From(request.Note),
                request.Quantity,
                ShoppingListRules.Parse<MeasurementUnit>(request.Unit),
                request.PriceAmount,
                ShoppingListRules.ParseEnum<PriceBasis>(request.PriceBasis)
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
