using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Authentication.ConfirmEmail;
using Cartly.Web.Configurations;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Authentication.ConfirmEmail;

/// <summary>Confirms an email with the code from its confirmation link; the account can then sign in.</summary>
public class ConfirmEmailEndpoint(IMediator mediator)
    : Endpoint<ConfirmEmailRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/auth/confirm-email");
        AllowAnonymous();
        Options(builder =>
            builder.RequireRateLimiting(RateLimitingConfigurations.AuthenticationPolicy)
        );

        Summary(s =>
        {
            s.Summary = "Confirm an email address";
            s.Description =
                "Takes the userId and code from the link in the confirmation email. The account "
                + "can sign in afterwards.";
            s.ExampleRequest = new ConfirmEmailRequest { UserId = 1, Code = "Q2ZESjhB..." };
            s.Responses[204] = "Confirmed";
            s.Responses[429] = "Too many attempts from this address";
            s.Responses[400] = "Invalid request data, or a wrong or expired code";
        });

        Tags("Auth");

        Description(builder =>
            builder
                .Accepts<ConfirmEmailRequest>()
                .Produces(204)
                .ProducesProblem(400)
                .ProducesProblem(429)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        ConfirmEmailRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ConfirmEmailCommand(UserId.From(request.UserId), request.Code),
            cancellationToken
        );
        return result.ToNoContentResult();
    }
}
