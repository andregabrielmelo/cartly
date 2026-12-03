using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Members.Leave;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists.Leave;

public class LeaveEndpoint(IMediator mediator)
    : Endpoint<LeaveShoppingListRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        // "me" is the caller's own membership, as in /users/me.
        Delete("/shopping-lists/{id}/members/me");

        Summary(s =>
        {
            s.Summary = "Leave a list shared with you";
            s.Description =
                "Ends your own membership: you lose access at once. The owner deletes the list "
                + "instead.";
            s.Responses[204] = "You left";
            s.Responses[404] = "No such list, or not shared with you";
            s.Responses[409] = "You're the owner";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<LeaveShoppingListRequest>()
                .Produces(204)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        LeaveShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new LeaveShoppingListCommand(ShoppingListId.From(request.Id)),
            cancellationToken
        );
        return result.ToNoContentResult();
    }
}
