using Cartly.UseCases.Authentication.ChangePassword;
using Cartly.UseCases.Interfaces;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Authentication.ChangePassword;

/// <summary>
/// Changes the caller's password. The account's security stamp changes, so Identity ends every
/// other session at its next stamp check; this one gets a new cookie, so it carries on.
/// </summary>
public class ChangePasswordEndpoint(IMediator mediator, ICurrentUser currentUser)
    : Endpoint<ChangePasswordRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/auth/change-password");

        Summary(s =>
        {
            s.Summary = "Change the password";
            s.Description =
                "Checks the current password and sets the new one. Other sessions end within "
                + "minutes; this one stays signed in.";
            s.ExampleRequest = new ChangePasswordRequest
            {
                CurrentPassword = "correct horse battery staple",
                NewPassword = "a new and longer passphrase",
            };
            s.Responses[204] = "Changed; this session stays signed in";
            s.Responses[400] = "Invalid request data, a wrong current password, or a weak one";
            s.Responses[401] = "Not signed in";
        });

        Tags("Auth");

        Description(builder =>
            builder
                .Accepts<ChangePasswordRequest>()
                .Produces(204)
                .ProducesProblem(400)
                .ProducesProblem(401)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result.Unauthorized().ToProblem();
        }
        var userId = currentUser.Id.Value;

        var result = await mediator.Send(
            new ChangePasswordCommand(userId, request.CurrentPassword, request.NewPassword),
            cancellationToken
        );
        return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
    }
}
