using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Users.Register;
using Cartly.Web.Configurations;

namespace Cartly.Web.Endpoints.Authentication.Register;

/// <summary>
/// Creates an account and emails its confirmation link. It signs in (<see cref="Login.LoginEndpoint"/>)
/// once the email is confirmed, so registration returns no tokens.
/// </summary>
public class RegisterEndpoint(IMediator mediator)
    : Endpoint<RegisterRequest, Results<Created, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/auth/register");
        AllowAnonymous();
        Options(builder =>
            builder.RequireRateLimiting(RateLimitingConfigurations.AuthenticationPolicy)
        );

        Summary(s =>
        {
            s.Summary = "Register";
            s.Description =
                "Creates an account and emails a link that confirms the address. Sign in "
                + "(POST /auth/login) once it's confirmed.";
            s.ExampleRequest = new RegisterRequest
            {
                Name = "Ada Lovelace",
                Email = "ada@example.com",
                Password = "correct horse battery staple",
            };
            s.Responses[201] = "Account created; the confirmation email is on its way";
            s.Responses[400] = "Invalid request data";
            s.Responses[409] = "An account with this email already exists";
            s.Responses[429] = "Too many attempts from this address";
        });

        Tags("Auth");

        Description(builder =>
            builder
                .Accepts<RegisterRequest>()
                .Produces(201)
                .ProducesProblem(400)
                .ProducesProblem(409)
                .ProducesProblem(429)
        );
    }

    public override async Task<Results<Created, ProblemHttpResult>> ExecuteAsync(
        RegisterRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new RegisterUserCommand(
                UserName.From(request.Name),
                EmailAddress.From(request.Email),
                request.Password
            ),
            cancellationToken
        );
        return result switch
        {
            UserId => TypedResults.Created("/users/me"),
            Error error => error.ToProblem(),
        };
    }
}
