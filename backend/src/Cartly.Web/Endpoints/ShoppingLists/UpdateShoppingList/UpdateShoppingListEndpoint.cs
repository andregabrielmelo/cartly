using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.UpdateShoppingList;

namespace Cartly.Web.Endpoints.ShoppingLists.UpdateShoppingList;

public class UpdateShoppingListEndpoint(IMediator mediator)
    : Endpoint<UpdateShoppingListRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Patch("/shopping-lists/{id}");

        Summary(s =>
        {
            s.Summary = "Change a shopping list";
            s.Description =
                "Changes the list's name or store, like a PATCH: fields left out keep their "
                + "value. Owner only.";
            s.ExampleRequest = new UpdateShoppingListRequest { Name = "Party" };
            s.Responses[200] = "The changed list";
            s.Responses[400] = "Invalid request data";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list changed at the same time";
            s.Responses[412] = "The If-Match version is stale";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<UpdateShoppingListRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(412)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        UpdateShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new UpdateShoppingListCommand(
                ShoppingListId.From(request.Id),
                EntityTags.ExpectedVersion(request.IfMatch),
                request.Name is null ? null : ShoppingListName.From(request.Name),
                string.IsNullOrWhiteSpace(request.Store) ? null : StoreName.From(request.Store),
                request.ClearStore
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
