using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Users.GetUser;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.Users.GetUser;

public class GetUserEndpoint(IMediator mediator)
    : Endpoint<GetUserByIdRequest, Results<Ok<UserRecord>, ProblemHttpResult>, GetUserByIdMapper>
{
    public override void Configure()
    {
        Get("/users/{id}");
        Permissions(Permission.UsersRead);

        Summary(s =>
        {
            s.Summary = "Get a user by Id";
            s.Description = "Get a user with the specified Id.";
            s.ExampleRequest = new GetUserByIdRequest { Id = 1 };
            s.ResponseExamples[200] = new UserRecord(1, "Sample User", null);

            s.Params[ResponseShapingParameters.Fields] =
                $"Properties to return, comma-separated: {FieldsParameter.Describe<UserRecord>()}; id always comes back (default every property)";

            s.Responses[200] = "User obtained successfully";
            s.Responses[403] = $"Requires the {Permission.UsersRead.Value} permission";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "User not found";
        });

        Tags("Users");

        Description(builder =>
            builder
                .Accepts<GetUserByIdRequest>()
                .Produces<UserRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<Ok<UserRecord>, ProblemHttpResult>> ExecuteAsync(
        GetUserByIdRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new GetUserQuery(UserId.From(request.Id)),
            cancellationToken
        );
        HttpContext.SelectFields<UserRecord>(request.Fields);
        return result.ToOkResult(Map.FromEntity);
    }
}
