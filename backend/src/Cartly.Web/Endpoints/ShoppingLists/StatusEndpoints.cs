using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.ChangeStatus;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class ChangeShoppingListStatusRequest
{
    public Guid Id { get; set; }

    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }
}

/// <summary>The owner's status changes: one route each, sharing everything else.</summary>
public abstract class StatusEndpoint(IMediator mediator, ShoppingListTransition transition)
    : Endpoint<ChangeShoppingListStatusRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    protected void Configure(string route, string summary, string description)
    {
        Post(route);

        Summary(s =>
        {
            s.Summary = summary;
            s.Description = description + " Owner only.";
            s.Responses[200] = "The list";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "Not allowed in the list's status, or it changed at the same time";
            s.Responses[412] = "The If-Match version is stale";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<ChangeShoppingListStatusRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(412)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        ChangeShoppingListStatusRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new ChangeShoppingListStatusCommand(
                ShoppingListId.From(request.Id),
                EntityTags.ExpectedVersion(request.IfMatch),
                transition
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public class ReopenEndpoint(IMediator mediator)
    : StatusEndpoint(mediator, ShoppingListTransition.Reopen)
{
    public override void Configure() =>
        Configure(
            "/lists/{id}/reopen",
            "Reopen a completed list",
            "Takes a completed list out of the history and back to shopping."
        );
}

public class ArchiveEndpoint(IMediator mediator)
    : StatusEndpoint(mediator, ShoppingListTransition.Archive)
{
    public override void Configure() =>
        Configure(
            "/lists/{id}/archive",
            "Archive a list",
            "Sets a list aside, out of the active lists and the history."
        );
}

public class RestoreEndpoint(IMediator mediator)
    : StatusEndpoint(mediator, ShoppingListTransition.Restore)
{
    public override void Configure() =>
        Configure(
            "/lists/{id}/restore",
            "Restore an archived list",
            "Brings an archived list back to where it was."
        );
}

public sealed class ChangeShoppingListStatusValidator : Validator<ChangeShoppingListStatusRequest>
{
    public ChangeShoppingListStatusValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
