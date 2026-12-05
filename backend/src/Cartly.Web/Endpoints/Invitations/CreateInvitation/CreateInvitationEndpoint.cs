using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Invitations.CreateInvitation;
using Cartly.Web.Configurations;

namespace Cartly.Web.Endpoints.Invitations.CreateInvitation;

public class CreateInvitationEndpoint(IMediator mediator)
    : Endpoint<
        CreateInvitationRequest,
        Results<Created<CreatedInvitationResponse>, ProblemHttpResult>
    >
{
    public override void Configure()
    {
        Post("/shopping-lists/{id}/invitations");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Invite someone to a list";
            s.Description =
                "Creates an invitation by email (single use, only for that confirmed address, and "
                + "emailed to it) or a link for up to maxUses people. The token is returned only "
                + "now; share it as /invite#t={token}. Owner only.";
            s.ExampleRequest = new CreateInvitationRequest { Email = "bea@example.com" };
            s.Responses[201] = "The invitation and its token";
            s.Responses[400] = "Invalid request data";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "Too many open invitations";
            s.Responses[429] = "Too many invitations; try again later";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<CreateInvitationRequest>()
                .Produces<CreatedInvitationResponse>(201, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(429)
        );
    }

    public override async Task<
        Results<Created<CreatedInvitationResponse>, ProblemHttpResult>
    > ExecuteAsync(CreateInvitationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateInvitationCommand(
                ShoppingListId.From(request.Id),
                string.IsNullOrWhiteSpace(request.Email) ? null : new EmailAddress(request.Email),
                request.ExpiresInDays,
                request.MaxUses
            ),
            cancellationToken
        );
        return result.ToCreatedResult(
            created => $"/shopping-lists/{request.Id}/invitations/{created.Invitation.Id.Value}",
            created => new CreatedInvitationResponse(
                InvitationRecord.From(created.Invitation),
                created.Token,
                created.EmailSent
            )
        );
    }
}
