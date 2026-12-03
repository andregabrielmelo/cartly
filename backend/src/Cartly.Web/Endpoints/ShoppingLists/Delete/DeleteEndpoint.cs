using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Delete;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists.Delete;

public class DeleteEndpoint(IMediator mediator)
    : Endpoint<DeleteShoppingListRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/shopping-lists/{id}");

        Summary(s =>
        {
            s.Summary = "Delete a shopping list";
            s.Description = "Deletes a list and its items for good. Owner only.";
            s.Responses[204] = "Deleted";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list changed at the same time";
            s.Responses[412] = "The If-Match version is stale";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<DeleteShoppingListRequest>()
                .Produces(204)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(412)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        DeleteShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new DeleteShoppingListCommand(
                ShoppingListId.From(request.Id),
                EntityTags.ExpectedVersion(request.IfMatch)
            ),
            cancellationToken
        );
        return result.ToNoContentResult();
    }
}
