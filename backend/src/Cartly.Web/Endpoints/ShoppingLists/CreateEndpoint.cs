using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.ShoppingLists.Create;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class CreateShoppingListRequest
{
    public required string Name { get; set; }

    /// <summary>BRL, USD or EUR. Leave it out for the default currency.</summary>
    public string? Currency { get; set; }

    public string? Store { get; set; }

    /// <summary>An optional budget, in the list's currency. It only warns.</summary>
    public decimal? Budget { get; set; }
}

public class CreateEndpoint(IMediator mediator)
    : Endpoint<CreateShoppingListRequest, Results<Created<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/lists");

        Summary(s =>
        {
            s.Summary = "Create a shopping list";
            s.Description = "Creates an active list that you own.";
            s.ExampleRequest = new CreateShoppingListRequest
            {
                Name = "Weekly groceries",
                Currency = "BRL",
                Store = "Corner market",
                Budget = 350m,
            };
            s.Responses[201] = "The new list";
            s.Responses[400] = "Invalid request data";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<CreateShoppingListRequest>()
                .Produces<ShoppingListRecord>(201, "application/json")
                .ProducesProblem(400)
        );
    }

    public override async Task<
        Results<Created<ShoppingListRecord>, ProblemHttpResult>
    > ExecuteAsync(CreateShoppingListRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateShoppingListCommand(
                ShoppingListName.From(request.Name),
                ShoppingListRules.Parse<Currency>(request.Currency),
                string.IsNullOrWhiteSpace(request.Store) ? null : StoreName.From(request.Store),
                request.Budget
            ),
            cancellationToken
        );
        if (result.IsSuccess)
        {
            HttpContext.Response.SetETag(result.Value.Version);
        }
        return result.ToCreatedResult(list => $"/lists/{list.Id.Value}", ShoppingListRecord.From);
    }
}

public sealed class CreateShoppingListValidator : Validator<CreateShoppingListRequest>
{
    public CreateShoppingListValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Text(ShoppingListName.MaxLength);
        RuleFor(x => x.Currency).OneOf<CreateShoppingListRequest, Currency>();
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
        RuleFor(x => x.Budget).GreaterThan(0).Amount();
    }
}
