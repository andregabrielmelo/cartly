using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Users;
using Cartly.UseCases.Users.Update;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Users.Update;

public class UpdateEndpoint(IMediator mediator)
    : Endpoint<
        UpdateUserRequest,
        Results<Ok<UpdateUserResponse>, ProblemHttpResult>,
        UpdateUserMapper
    >
{
    public override void Configure()
    {
        Put("/users/{id}");

        Summary(s =>
        {
            s.Summary = "Update a user";
            s.Description =
                "Updates a user's name and, optionally, phone number. "
                + "Phone fields left out keep their saved value; the ones sent replace it. "
                + "A user without a phone number must send both the country code and the number. "
                + "Send an empty extension to remove it. "
                + "Users may update their own profile; "
                + "updating anyone else's requires the users:write permission.";
            s.ExampleRequest = new UpdateUserRequest
            {
                Id = 1,
                Name = "Sample User",
                PhoneNumber = "555 0100",
                PhoneCountryCode = "+1",
            };
            s.ResponseExamples[200] = new UpdateUserResponse(
                new UserRecord(1, "Sample User", "+1 555 0100")
            );

            s.Responses[200] = "User updated successfully";
            s.Responses[400] = "Invalid request data";
            s.Responses[403] = "Not your profile, and no users:write permission";
            s.Responses[404] = "User not found";
        });

        Tags("Users");

        Description(builder =>
            builder
                .Accepts<UpdateUserRequest>()
                .Produces<UpdateUserResponse>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(403)
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<Ok<UpdateUserResponse>, ProblemHttpResult>> ExecuteAsync(
        UpdateUserRequest request,
        CancellationToken cancellationToken
    )
    {
        var command = new UpdateUserCommand(
            UserId.From(request.Id),
            UserName.From(request.Name),
            request.PhoneNumber,
            request.PhoneCountryCode,
            request.PhoneExtension
        );
        var result = await mediator.Send(command, cancellationToken);

        return result.ToOkResult<UserDto, UpdateUserResponse>(Map.FromEntity);
    }
}
