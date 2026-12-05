using Cartly.UseCases.Invitations.PreviewInvitation;
using Cartly.Web.Configurations;

namespace Cartly.Web.Endpoints.Invitations.PreviewInvitation;

/// <summary>
/// An action route, kept on purpose (ADR 022): the resource's natural URL would hold the secret
/// token, so the token travels in a POST body instead.
/// </summary>
public class PreviewInvitationEndpoint(IMediator mediator)
    : Endpoint<PreviewInvitationRequest, Results<Ok<InvitationPreviewResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/invitations/preview");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Preview an invitation";
            s.Description =
                "The list's id and name and who invited you, before you join it. A "
                + "POST, so the token stays out of URLs, and link previews and prefetching never "
                + "see it.";
            s.Responses[200] = "The invitation";
            s.Responses[404] = "The invitation is not valid (unknown, expired, revoked or used up)";
            s.Responses[429] = "Too many attempts; try again later";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<PreviewInvitationRequest>()
                .Produces<InvitationPreviewResponse>(200, "application/json")
                .ProducesProblem(404)
                .ProducesProblem(429)
        );
    }

    public override async Task<
        Results<Ok<InvitationPreviewResponse>, ProblemHttpResult>
    > ExecuteAsync(PreviewInvitationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new PreviewInvitationQuery(request.Token),
            cancellationToken
        );
        return result.ToOkResult(preview => new InvitationPreviewResponse(
            preview.ListId.Value,
            preview.ListName.Value,
            preview.InvitedBy?.Value,
            preview.ForEmail
        ));
    }
}
