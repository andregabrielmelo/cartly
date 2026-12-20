using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Guests.Create;
using Cartly.Web.Configurations;

namespace Cartly.Web.Endpoints.Guests.Create;

/// <summary>
/// "Try it as a guest": makes a throwaway account with sample lists and signs it in, so someone
/// can see Cartly without registering (ADR 048). An action route under <c>/auth</c>, like login:
/// what the client gets is a session, not a resource it addresses later.
/// </summary>
public class CreateGuestEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/auth/guest");
        AllowAnonymous();
        Options(builder => builder.RequireRateLimiting(RateLimitingConfigurations.GuestsPolicy));

        Summary(s =>
        {
            s.Summary = "Sign in as a guest";
            s.Description =
                "Creates a guest account with two sample lists, one shared with a made-up friend "
                + "and one they share back, and sets the session cookie. The account and its lists "
                + "are deleted after 24 hours. Guests can't invite people by email.";
            s.Responses[204] = "Signed in as a new guest; the response sets the session cookie";
            s.Responses[429] = "Too many guests from this address";
            s.Responses[503] = "Too many guest accounts exist right now";
        });

        Tags("Auth");

        Description(builder => builder.Produces(204).ProducesProblem(429).ProducesProblem(503));
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(new CreateGuestCommand(), cancellationToken);
        return result switch
        {
            UserId => TypedResults.NoContent(),
            Error error => error.ToProblem(),
        };
    }
}
