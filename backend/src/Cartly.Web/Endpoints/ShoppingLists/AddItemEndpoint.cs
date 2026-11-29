using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists.Items.Add;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class AddShoppingListItemRequest
{
    /// <summary>The list's id, from the route.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Optional: the item's id, a UUID you make (v7 preferred). Sending the same id again
    /// changes nothing, so a retried request never adds a second item.
    /// </summary>
    public Guid? ItemId { get; set; }

    public required string Name { get; set; }

    /// <summary>Produce, Bakery, Meat, Dairy, Frozen, Pantry, Beverages, Household, PersonalCare or Other (default).</summary>
    public string? Category { get; set; }

    public string? Note { get; set; }

    public decimal? Quantity { get; set; }

    /// <summary>Piece (default), Pack, Kilogram, Gram, Liter or Milliliter.</summary>
    public string? Unit { get; set; }

    /// <summary>The price, in the list's currency.</summary>
    public decimal? PriceAmount { get; set; }

    /// <summary>PerUnit (default: the price of one unit) or LineTotal (the price of the whole line).</summary>
    public string? PriceBasis { get; set; }
}

public class AddItemEndpoint(IMediator mediator)
    : Endpoint<AddShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post("/lists/{id}/items");

        Summary(s =>
        {
            s.Summary = "Add an item";
            s.Description = "Adds an item at the end of an active list, and returns the list.";
            s.ExampleRequest = new AddShoppingListItemRequest
            {
                Name = "Apples",
                Category = "Produce",
                Quantity = 1.5m,
                Unit = "Kilogram",
                PriceAmount = 9.99m,
                PriceBasis = "PerUnit",
            };
            s.Responses[200] = "The list with the item";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "The list isn't active or is full";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<AddShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        AddShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new AddShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                request.ItemId is not null ? ShoppingListItemId.From(request.ItemId.Value) : null,
                ShoppingListItemName.From(request.Name),
                ShoppingListRules.ParseEnum<ShoppingListItemCategory>(request.Category),
                string.IsNullOrWhiteSpace(request.Note)
                    ? null
                    : ShoppingListItemNote.From(request.Note),
                request.Quantity,
                ShoppingListRules.Parse<MeasurementUnit>(request.Unit),
                request.PriceAmount,
                ShoppingListRules.ParseEnum<PriceBasis>(request.PriceBasis)
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class AddShoppingListItemValidator : Validator<AddShoppingListItemRequest>
{
    public AddShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEqual(Guid.Empty);
        RuleFor(x => x.Name).NotEmpty().Text(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Category).OneOfEnum<AddShoppingListItemRequest, ShoppingListItemCategory>();
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
        RuleFor(x => x.Quantity).QuantityValue();
        RuleFor(x => x.Unit).OneOf<AddShoppingListItemRequest, MeasurementUnit>();
        RuleFor(x => x.PriceAmount).Amount();
        RuleFor(x => x.PriceBasis).OneOfEnum<AddShoppingListItemRequest, PriceBasis>();
    }
}
