using Cartly.UseCases.Invitations.Accept;
using Cartly.Web.Configurations;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Invitations;

public class AcceptEndpoint(IMediator mediator)
    : Endpoint<InvitationTokenRequest, Results<Ok<AcceptInvitationResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/invitations/accept");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Accept an invitation";
            s.Description =
                "Joins you to the list with the invitation's role. Accepting a list you're "
                + "already on changes nothing. An email invitation needs your confirmed email to "
                + "be the invitee's.";
            s.Responses[200] = "You're on the list";
            s.Responses[403] = "The invitation is for another email address";
            s.Responses[404] = "The invitation is not valid (unknown, expired, revoked or used up)";
            s.Responses[429] = "Too many attempts; try again later";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<InvitationTokenRequest>()
                .Produces<AcceptInvitationResponse>(200, "application/json")
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(429)
        );
    }

    public override async Task<
        Results<Ok<AcceptInvitationResponse>, ProblemHttpResult>
    > ExecuteAsync(InvitationTokenRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new AcceptInvitationCommand(request.Token),
            cancellationToken
        );
        return result.ToOkResult(accepted => new AcceptInvitationResponse(accepted.ListId.Value));
    }
}
