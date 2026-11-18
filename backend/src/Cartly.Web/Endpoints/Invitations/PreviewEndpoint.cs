using Cartly.UseCases.Invitations.Preview;
using Cartly.Web.Configurations;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Invitations;

public class PreviewEndpoint(IMediator mediator)
    : Endpoint<InvitationTokenRequest, Results<Ok<InvitationPreviewResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/invitations/preview");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Preview an invitation";
            s.Description =
                "The list's name, who invited you and the role, before you accept. A POST, so "
                + "link previews and prefetching never see it.";
            s.Responses[200] = "The invitation";
            s.Responses[404] = "The invitation is not valid (unknown, expired, revoked or used up)";
            s.Responses[429] = "Too many attempts; try again later";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<InvitationTokenRequest>()
                .Produces<InvitationPreviewResponse>(200, "application/json")
                .ProducesProblem(404)
                .ProducesProblem(429)
        );
    }

    public override async Task<
        Results<Ok<InvitationPreviewResponse>, ProblemHttpResult>
    > ExecuteAsync(InvitationTokenRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new PreviewInvitationQuery(request.Token),
            cancellationToken
        );
        return result.ToOkResult(preview => new InvitationPreviewResponse(
            preview.ListName.Value,
            preview.InvitedBy?.Value,
            preview.Role.ToString(),
            preview.ForEmail
        ));
    }
}
