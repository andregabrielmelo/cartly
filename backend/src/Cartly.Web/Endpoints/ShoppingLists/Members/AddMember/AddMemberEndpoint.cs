using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Invitations.Accept;
using Cartly.Web.Configurations;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists.Members.AddMember;

public class AddMemberEndpoint(IMediator mediator)
    : Endpoint<AddMemberRequest, Results<Created<AddMemberResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/shopping-lists/{id}/members");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Join a list with an invitation";
            s.Description =
                "Accepts an invitation: makes you a member of the list with the invitation's "
                + "role. Joining a list you're already on changes nothing. An email invitation "
                + "needs your confirmed email to be the invitee's.";
            s.ExampleRequest = new AddMemberRequest { InvitationToken = "token-from-the-link" };
            s.Responses[201] = "You're on the list";
            s.Responses[403] = "The invitation is for another email address";
            s.Responses[404] =
                "The invitation is not valid (unknown, expired, revoked, used up, or for another list)";
            s.Responses[429] = "Too many attempts; try again later";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<AddMemberRequest>()
                .Produces<AddMemberResponse>(201, "application/json")
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(429)
        );
    }

    public override async Task<Results<Created<AddMemberResponse>, ProblemHttpResult>> ExecuteAsync(
        AddMemberRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new AcceptInvitationCommand(ShoppingListId.From(request.Id), request.InvitationToken),
            cancellationToken
        );
        return result.ToCreatedResult(
            member => $"/shopping-lists/{member.ListId.Value}/members/{member.UserId.Value}",
            member => new AddMemberResponse(
                member.ListId.Value,
                member.UserId.Value,
                member.Role.ToString()
            )
        );
    }
}
