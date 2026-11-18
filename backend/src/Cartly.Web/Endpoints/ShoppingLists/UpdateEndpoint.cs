using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.ShoppingLists.Update;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class UpdateShoppingListRequest
{
    public Guid Id { get; set; }

    /// <summary>The ETag you loaded the list with. When sent and stale, nothing changes (412).</summary>
    [FromHeader("If-Match", isRequired: false)]
    public string? IfMatch { get; set; }

    public string? Name { get; set; }

    public string? Store { get; set; }

    /// <summary>Removes the store.</summary>
    public bool ClearStore { get; set; }

    /// <summary>Only while no item has a price. Removes the budget unless one is sent too.</summary>
    public string? Currency { get; set; }

    public decimal? Budget { get; set; }

    /// <summary>Removes the budget.</summary>
    public bool ClearBudget { get; set; }
}

public class UpdateEndpoint(IMediator mediator)
    : Endpoint<UpdateShoppingListRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Patch("/lists/{id}");

        Summary(s =>
        {
            s.Summary = "Change a shopping list";
            s.Description =
                "Changes the name, store, currency or budget of an active list, like a PATCH: "
                + "fields left out keep their value. Owner only.";
            s.ExampleRequest = new UpdateShoppingListRequest { Name = "Party", Budget = 500m };
            s.Responses[200] = "The changed list";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] =
                "The list isn't active, the currency is locked by prices, or it changed at the same time";
            s.Responses[412] = "The If-Match version is stale";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<UpdateShoppingListRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(412)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        UpdateShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new UpdateShoppingListCommand(
                ShoppingListId.From(request.Id),
                EntityTags.ExpectedVersion(request.IfMatch),
                request.Name is null ? null : ShoppingListName.From(request.Name),
                string.IsNullOrWhiteSpace(request.Store) ? null : StoreName.From(request.Store),
                request.ClearStore,
                ShoppingListRules.Parse<Currency>(request.Currency),
                request.Budget,
                request.ClearBudget
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class UpdateShoppingListValidator : Validator<UpdateShoppingListRequest>
{
    public UpdateShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).Text(ShoppingListName.MaxLength);
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
        RuleFor(x => x.Currency).OneOf<UpdateShoppingListRequest, Currency>();
        RuleFor(x => x.Budget).GreaterThan(0).Amount();
    }
}
