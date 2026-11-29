using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Items.Add;

public class AddShoppingListItemHandler(
    ItemWrite write,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<AddShoppingListItemCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        AddShoppingListItemCommand command,
        CancellationToken cancellationToken
    )
    {
        var itemId = command.ItemId ?? ShoppingListItemId.New();
        return write.RunAsync(
            command.ListId,
            list =>
            {
                // A quantity is sent as a value and an optional unit (a piece when none is sent).
                Quantity? quantity = null;
                if (command.Quantity is not null || command.Unit is not null)
                {
                    if (command.Quantity is null)
                    {
                        return Result.Invalid(
                            new ValidationError("quantity", "A unit needs a quantity.")
                        );
                    }
                    var created = Quantity
                        .Create(command.Quantity.Value, command.Unit ?? MeasurementUnit.Piece)
                        .ForField("quantity");
                    if (!created.IsSuccess)
                    {
                        return created.Map();
                    }
                    quantity = created.Value;
                }

                // The unit price is always in the list's currency.
                Money? unitPrice = null;
                if (command.UnitPrice is not null)
                {
                    var created = Money
                        .Create(command.UnitPrice.Value, list.Currency)
                        .ForField("unitPrice");
                    if (!created.IsSuccess)
                    {
                        return created.Map();
                    }
                    unitPrice = created.Value;
                }

                return list.AddItem(
                    itemId,
                    command.Name,
                    command.Note,
                    quantity,
                    unitPrice,
                    currentUser.Id!.Value,
                    time.GetUtcNow()
                );
            },
            cancellationToken
        );
    }
}
