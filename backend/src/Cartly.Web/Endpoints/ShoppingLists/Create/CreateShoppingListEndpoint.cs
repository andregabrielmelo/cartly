using System.Globalization;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.Create;

namespace Cartly.Web.Endpoints.ShoppingLists.Create;

public class CreateShoppingListEndpoint(IMediator mediator)
    : Endpoint<CreateShoppingListRequest, Results<Created<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/shopping-lists");

        Summary(s =>
        {
            s.Summary = "Create a shopping list";
            s.Description = "Creates a list that you own, in the currency given.";
            s.ExampleRequest = new CreateShoppingListRequest
            {
                Name = "Weekly groceries",
                Store = "Corner market",
                Currency = "BRL",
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
                string.IsNullOrWhiteSpace(request.Store) ? null : StoreName.From(request.Store),
                Currency.FromName(request.Currency.Trim(), ignoreCase: true)
            ),
            cancellationToken
        );
        if (result.Value is ShoppingListDto list)
        {
            HttpContext.Response.Headers.ETag =
                $"\"{list.Version.ToString(CultureInfo.InvariantCulture)}\"";
        }
        return result.ToCreatedResult(
            list => $"/shopping-lists/{list.Id.Value}",
            ShoppingListRecord.From
        );
    }
}
