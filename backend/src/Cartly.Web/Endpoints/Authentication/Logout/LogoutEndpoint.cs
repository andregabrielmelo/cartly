using Cartly.UseCases.Authentication.Logout;

namespace Cartly.Web.Endpoints.Authentication.Logout;

/// <summary>Signs out: Identity deletes the session cookie (ADR 015).</summary>
public class LogoutEndpoint(IMediator mediator) : EndpointWithoutRequest<NoContent>
{
    public override void Configure()
    {
        Post("/auth/logout");

        Summary(s =>
        {
            s.Summary = "Sign out";
            s.Description = "Ends this session by deleting its cookie.";
            s.Responses[204] = "Signed out";
            s.Responses[401] = "Not signed in";
        });

        Tags("Auth");

        Description(builder => builder.Produces(204).ProducesProblem(401));
    }

    public override async Task<NoContent> ExecuteAsync(CancellationToken cancellationToken)
    {
        await mediator.Send(new LogoutCommand(), cancellationToken);
        return TypedResults.NoContent();
    }
}
