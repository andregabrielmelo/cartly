using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.GetShoppingList;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.ShoppingLists.GetShoppingList;

public class GetShoppingListEndpoint(IMediator mediator)
    : Endpoint<GetShoppingListRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get("/shopping-lists/{id}");

        Summary(s =>
        {
            s.Summary = "Get a shopping list";
            s.Description =
                "A list with its items, members and totals. Its version is also the ETag header, "
                + "to send back as If-Match on changes. The owner's and members' users come back "
                + "only when expanded.";
            s.Params[ResponseShapingParameters.Fields] =
                $"Properties to return, comma-separated: {FieldsParameter.Describe<ShoppingListRecord>()}; id and expanded relations always come back (default every property)";
            s.Params[ResponseShapingParameters.Expand] =
                $"Related users to fill in, comma-separated: {ExpandParameter.Describe<ShoppingListExpansions>()} (default none)";
            s.Responses[200] = "The list";
            s.Responses[400] = "Invalid fields or expand parameters";
            s.Responses[404] = "No such list, or not yours";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<GetShoppingListRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        GetShoppingListRequest request,
        CancellationToken cancellationToken
    )
    {
        var expand = Expand(request.Expand);
        HttpContext.SelectFields<ShoppingListRecord>(
            request.Fields,
            ExpandParameter.NamesOf(expand)
        );

        var result = await mediator.Send(
            new GetShoppingListQuery(ShoppingListId.From(request.Id), expand),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }

    // The validator has checked the parameter, so it always parses here.
    private static ShoppingListExpansions Expand(string? value) =>
        ExpandParameter.TryParse<ShoppingListExpansions>(value, out var expand)
            ? expand
            : ShoppingListExpansions.None;
}
