using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Items.Remove;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class ItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }
}

public sealed class ItemRequestValidator : Validator<ItemRequest>
{
    public ItemRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
    }
}

public class RemoveItemEndpoint(IMediator mediator)
    : Endpoint<ItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/lists/{id}/items/{itemId}");

        Summary(s =>
        {
            s.Summary = "Remove an item";
            s.Description =
                "Removes an item from an active list. Removing one that's already gone succeeds.";
            s.Responses[200] = "The list without the item";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list isn't active";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<ItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        ItemRequest request,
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
