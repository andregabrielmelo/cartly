using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.ShoppingListMembers.Remove;
using Cartly.Web.Endpoints.ShoppingLists;

namespace Cartly.Web.Endpoints.ShoppingListMembers.Remove;

public class RemoveMemberEndpoint(IMediator mediator)
    : Endpoint<RemoveMemberRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/shopping-lists/{id}/members/{userId:int}");

        Summary(s =>
        {
            s.Summary = "Remove a member";
            s.Description =
                "Takes someone off the list: they lose access at once, history included. Items "
                + "they added stay. Owner only.";
            s.Responses[200] = "The list";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "That's the owner";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<RemoveMemberRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        RemoveMemberRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new RemoveMemberCommand(ShoppingListId.From(request.Id), UserId.From(request.UserId)),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}
