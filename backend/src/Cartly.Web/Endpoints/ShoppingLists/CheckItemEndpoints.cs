using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Items.Check;

namespace Cartly.Web.Endpoints.ShoppingLists;

/// <summary>Check and uncheck: absolute operations, one route each, so repeating one is harmless.</summary>
public abstract class SetItemCheckedEndpoint(IMediator mediator, bool isChecked)
    : Endpoint<ItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    protected void Configure(string route, string summary, string description)
    {
        Post(route);

        Summary(s =>
        {
            s.Summary = summary;
            s.Description = description;
            s.Responses[200] = "The list";
            s.Responses[404] = "No such list or item, or not yours";
            s.Responses[409] = "The list is archived";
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
            new SetShoppingListItemCheckedCommand(
                ShoppingListId.From(request.Id),
                ShoppingListItemId.From(request.ItemId),
                isChecked
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public class CheckItemEndpoint(IMediator mediator) : SetItemCheckedEndpoint(mediator, true)
{
    public override void Configure() =>
        Configure(
            "/lists/{id}/items/{itemId}/check",
            "Check an item",
            "Puts the item in the cart; on a completed list, marks it bought."
        );
}

public class UncheckItemEndpoint(IMediator mediator) : SetItemCheckedEndpoint(mediator, false)
{
    public override void Configure() =>
        Configure(
            "/lists/{id}/items/{itemId}/uncheck",
            "Uncheck an item",
            "Takes the item out of the cart; on a completed list, marks it not bought."
        );
}
