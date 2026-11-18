using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.Complete;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class CompleteShoppingListRequest
{
    public Guid Id { get; set; }

    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }

    /// <summary>The day of the trip, in your own calendar.</summary>
    public DateOnly ShoppedOn { get; set; }

    /// <summary>Copies the items not bought to a new active list.</summary>
    public bool CarryOver { get; set; }
}

/// <param name="CarryOverListId">The new list with the items not bought, when one was made.</param>
public sealed record CompleteShoppingListResponse(ShoppingListRecord List, Guid? CarryOverListId);

public class CompleteEndpoint(IMediator mediator)
    : Endpoint<
        CompleteShoppingListRequest,
        Results<Ok<CompleteShoppingListResponse>, ProblemHttpResult>
    >
{
    public override void Configure()
    {
        Post("/lists/{id}/complete");

        Summary(s =>
        {
            s.Summary = "Complete the trip";
            s.Description =
                "Items in the cart become bought and the rest not bought, and the list moves to "
                + "the history. Needs at least one item in the cart.";
            s.ExampleRequest = new CompleteShoppingListRequest
            {
                ShoppedOn = new DateOnly(2026, 11, 17),
                CarryOver = true,
            };
            s.Responses[200] = "The completed list, and the carry-over list's id";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] =
                "The list isn't active, nothing is in the cart, or it changed at the same time";
            s.Responses[412] = "The If-Match version is stale";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<CompleteShoppingListRequest>()
                .Produces<CompleteShoppingListResponse>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(412)
        );
    }

    public override async Task<
        Results<Ok<CompleteShoppingListResponse>, ProblemHttpResult>
    > ExecuteAsync(CompleteShoppingListRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CompleteShoppingListCommand(
                ShoppingListId.From(request.Id),
                EntityTags.ExpectedVersion(request.IfMatch),
                request.ShoppedOn,
                request.CarryOver
            ),
            cancellationToken
        );
        if (result.IsSuccess)
        {
            HttpContext.Response.SetETag(result.Value.List.Version);
        }
        return result.ToOkResult(completed => new CompleteShoppingListResponse(
            ShoppingListRecord.From(completed.List),
            completed.CarryOverListId?.Value
        ));
    }
}

public sealed class CompleteShoppingListValidator : Validator<CompleteShoppingListRequest>
{
    public CompleteShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ShoppedOn).NotEmpty();
    }
}
