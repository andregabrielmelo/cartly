using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Invitations.ListInvitations;

namespace Cartly.Web.Endpoints.Invitations.ListInvitations;

public class ListInvitationsEndpoint(IMediator mediator)
    : Endpoint<
        ListInvitationsRequest,
        Results<Ok<IReadOnlyList<InvitationRecord>>, ProblemHttpResult>
    >
{
    public override void Configure()
    {
        Get("/shopping-lists/{id}/invitations");

        Summary(s =>
        {
            s.Summary = "List a list's open invitations";
            s.Description = "The invitations that can still be used, without tokens. Owner only.";
            s.Responses[200] = "The open invitations";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<ListInvitationsRequest>()
                .Produces<IReadOnlyList<InvitationRecord>>(200, "application/json")
                .ProducesProblem(403)
                .ProducesProblem(404)
        );
    }

    public override async Task<
        Results<Ok<IReadOnlyList<InvitationRecord>>, ProblemHttpResult>
    > ExecuteAsync(ListInvitationsRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new ListInvitationsQuery(ShoppingListId.From(request.Id)),
            cancellationToken
        );
        return result.ToOkResult<
            IReadOnlyList<UseCases.Invitations.InvitationDto>,
            IReadOnlyList<InvitationRecord>
        >(invitations => [.. invitations.Select(InvitationRecord.From)]);
    }
}
