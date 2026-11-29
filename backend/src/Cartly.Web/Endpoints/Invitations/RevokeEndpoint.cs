using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Invitations.Revoke;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Invitations;

public sealed class RevokeInvitationRequest
{
    public Guid Id { get; set; }

    public Guid InvitationId { get; set; }
}

public class RevokeEndpoint(IMediator mediator)
    : Endpoint<RevokeInvitationRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/lists/{id}/invitations/{invitationId}");

        Summary(s =>
        {
            s.Summary = "Revoke an invitation";
            s.Description = "Makes the invitation unusable at once. Owner only.";
            s.Responses[204] = "Revoked";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list or invitation, or not yours";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<RevokeInvitationRequest>()
                .Produces(204)
                .ProducesProblem(403)
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        RevokeInvitationRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new RevokeInvitationCommand(
                ShoppingListId.From(request.Id),
                ListInvitationId.From(request.InvitationId)
            ),
            cancellationToken
        );
        return result.ToNoContentResult();
    }
}

public sealed class RevokeInvitationValidator : Validator<RevokeInvitationRequest>
{
    public RevokeInvitationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InvitationId).NotEmpty();
    }
}
