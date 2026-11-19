using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.UseCases.ShoppingLists.Members.ChangeRole;
using Cartly.UseCases.ShoppingLists.Members.Leave;
using Cartly.UseCases.ShoppingLists.Members.Remove;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class MemberRequest
{
    public Guid Id { get; set; }

    public int UserId { get; set; }
}

public sealed class ChangeMemberRoleRequest
{
    public Guid Id { get; set; }

    public int UserId { get; set; }

    /// <summary>Editor or Viewer.</summary>
    public required string Role { get; set; }
}

public class ChangeMemberRoleEndpoint(IMediator mediator)
    : Endpoint<ChangeMemberRoleRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Put("/lists/{id}/members/{userId}");

        Summary(s =>
        {
            s.Summary = "Change a member's role";
            s.Description = "Makes a member an Editor or a Viewer. Owner only.";
            s.ExampleRequest = new ChangeMemberRoleRequest { Role = "Editor" };
            s.Responses[200] = "The list";
            s.Responses[400] = "Invalid role";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list or member, or not yours";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<ChangeMemberRoleRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(403)
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        ChangeMemberRoleRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ChangeMemberRoleCommand(
                ShoppingListId.From(request.Id),
                UserId.From(request.UserId),
                ShoppingListRules.ParseEnum<ShoppingListRole>(request.Role)!.Value
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class ChangeMemberRoleValidator : Validator<ChangeMemberRoleRequest>
{
    public ChangeMemberRoleValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(role =>
                string.Equals(role, "Editor", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Viewer", StringComparison.OrdinalIgnoreCase)
            )
            .WithMessage("Must be Editor or Viewer.");
    }
}

public class RemoveMemberEndpoint(IMediator mediator)
    : Endpoint<MemberRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Delete("/lists/{id}/members/{userId}");

        Summary(s =>
        {
            s.Summary = "Remove a member";
            s.Description =
                "Takes someone off the list: they lose access at once, history included. Items "
                + "they added stay. Owner only.";
            s.Responses[200] = "The list";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "That's the owner";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<MemberRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        MemberRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new RemoveMemberCommand(ShoppingListId.From(request.Id), UserId.From(request.UserId)),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class MemberRequestValidator : Validator<MemberRequest>
{
    public MemberRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.UserId).GreaterThan(0);
    }
}

public sealed class LeaveShoppingListRequest
{
    public Guid Id { get; set; }
}

public class LeaveEndpoint(IMediator mediator)
    : Endpoint<LeaveShoppingListRequest, Results<NoContent, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/lists/{id}/leave");

        Summary(s =>
        {
            s.Summary = "Leave a list shared with you";
            s.Description = "You lose access at once. The owner deletes the list instead.";
            s.Responses[204] = "You left";
            s.Responses[404] = "No such list, or not shared with you";
            s.Responses[409] = "You're the owner";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<LeaveShoppingListRequest>()
                .Produces(204)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        LeaveShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new LeaveShoppingListCommand(ShoppingListId.From(request.Id)),
            cancellationToken
        );
        return result.ToNoContentResult();
    }
}

public sealed class LeaveShoppingListValidator : Validator<LeaveShoppingListRequest>
{
    public LeaveShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
