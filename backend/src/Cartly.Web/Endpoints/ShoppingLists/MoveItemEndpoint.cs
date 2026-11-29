using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Items.Move;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class MoveShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }

    /// <summary>The item to place it after; leave it out to move the item to the top.</summary>
    public Guid? AfterItemId { get; set; }
}

public class MoveItemEndpoint(IMediator mediator)
    : Endpoint<MoveShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Put("/lists/{id}/items/{itemId}/position");

        Summary(s =>
        {
            s.Summary = "Move an item";
            s.Description = "Moves an item to just after another, or to the top.";
            s.Responses[200] = "The reordered list";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list or item, or not yours";
            s.Responses[409] = "The list isn't active";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<MoveShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        MoveShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new MoveShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                ShoppingListItemId.From(request.ItemId),
                request.AfterItemId is not null
                    ? ShoppingListItemId.From(request.AfterItemId.Value)
                    : null
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class MoveShoppingListItemValidator : Validator<MoveShoppingListItemRequest>
{
    public MoveShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.AfterItemId).NotEqual(Guid.Empty);
    }
}
