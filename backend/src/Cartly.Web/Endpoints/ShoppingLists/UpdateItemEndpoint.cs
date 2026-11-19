using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists.Items.Update;

namespace Cartly.Web.Endpoints.ShoppingLists;

public sealed class UpdateShoppingListItemRequest
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }

    public string? Name { get; set; }

    public string? Category { get; set; }

    public string? Note { get; set; }

    public bool ClearNote { get; set; }

    /// <summary>A new quantity; sent alone, it keeps the unit.</summary>
    public decimal? Quantity { get; set; }

    /// <summary>A new unit; sent alone, it keeps the quantity.</summary>
    public string? Unit { get; set; }

    public bool ClearQuantity { get; set; }

    public decimal? PriceAmount { get; set; }

    public string? PriceBasis { get; set; }

    public bool ClearPrice { get; set; }
}

public class UpdateItemEndpoint(IMediator mediator)
    : Endpoint<UpdateShoppingListItemRequest, Results<Ok<ShoppingListRecord>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Patch("/lists/{id}/items/{itemId}");

        Summary(s =>
        {
            s.Summary = "Change an item";
            s.Description =
                "Changes only the fields sent; the Clear flags remove the note, quantity or "
                + "price. A completed list takes only quantity and price corrections.";
            s.ExampleRequest = new UpdateShoppingListItemRequest { PriceAmount = 10.49m };
            s.Responses[200] = "The list with the changed item";
            s.Responses[400] = "Invalid request data";
            s.Responses[404] = "No such list or item, or not yours";
            s.Responses[409] = "Not allowed in the list's status";
        });

        Tags("ShoppingLists");

        Description(builder =>
            builder
                .Accepts<UpdateShoppingListItemRequest>()
                .Produces<ShoppingListRecord>(200, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(404)
                .ProducesProblem(409)
        );
    }

    public override async Task<Results<Ok<ShoppingListRecord>, ProblemHttpResult>> ExecuteAsync(
        UpdateShoppingListItemRequest request,
        CancellationToken cancellationToken
    )
    {
        var result = await mediator.Send(
            new UpdateShoppingListItemCommand(
                ShoppingListId.From(request.Id),
                ShoppingListItemId.From(request.ItemId),
                request.Name is null ? null : ShoppingListItemName.From(request.Name),
                ShoppingListRules.ParseEnum<ShoppingListItemCategory>(request.Category),
                string.IsNullOrWhiteSpace(request.Note)
                    ? null
                    : ShoppingListItemNote.From(request.Note),
                request.ClearNote,
                request.Quantity,
                ShoppingListRules.Parse<MeasurementUnit>(request.Unit),
                request.ClearQuantity,
                request.PriceAmount,
                ShoppingListRules.ParseEnum<PriceBasis>(request.PriceBasis),
                request.ClearPrice
            ),
            cancellationToken
        );
        return ShoppingListRecord.ToResponse(result, HttpContext.Response);
    }
}

public sealed class UpdateShoppingListItemValidator : Validator<UpdateShoppingListItemRequest>
{
    public UpdateShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Name).Text(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Category)
            .OneOfEnum<UpdateShoppingListItemRequest, ShoppingListItemCategory>();
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
        RuleFor(x => x.Quantity).QuantityValue();
        RuleFor(x => x.Unit).OneOf<UpdateShoppingListItemRequest, MeasurementUnit>();
        RuleFor(x => x.PriceAmount).Amount();
        RuleFor(x => x.PriceBasis).OneOfEnum<UpdateShoppingListItemRequest, PriceBasis>();
    }
}
