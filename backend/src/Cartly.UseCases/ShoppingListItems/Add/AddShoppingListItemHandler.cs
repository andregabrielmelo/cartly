using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Results;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListItems.Add;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.SharedKernel.Results;

public class AddShoppingListItemHandler(
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    TimeProvider time
) : ICommandHandler<AddShoppingListItemCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        AddShoppingListItemCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(command.ListId),
            cancellationToken
        );
        // Anyone on the list may change its items; someone not on it never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFoundError;
        }

        var itemId = command.ItemId ?? ShoppingListItemId.New();
        // A quantity is sent as a value and an optional unit (a piece when none is sent).
        Quantity? quantity = null;
        if (command.Quantity is not null || command.Unit is not null)
        {
            if (command.Quantity is null)
            {
                return ShoppingListErrors.ItemNeedsQuantity;
            }
            if (
                !Quantity
                    .Create(command.Quantity.Value, command.Unit ?? MeasurementUnit.Piece)
                    .ToUnion()
                    .TryGetValue(out quantity, out var error)
            )
            {
                return error;
            }
        }

        // The unit price is always in the list's currency.
        Money? unitPrice = null;
        if (command.UnitPrice is not null)
        {
            if (
                !Money
                    .Create(command.UnitPrice.Value, list.Currency)
                    .ToUnion()
                    .TryGetValue(out unitPrice, out var error)
            )
            {
                return error;
            }
        }

        // A full list throws TooManyItemsException (409).
        list.AddItem(
            itemId,
            command.Name,
            command.Note,
            quantity,
            unitPrice,
            userId.Value,
            time.GetUtcNow()
        );

        // A save that loses a race to another write throws ConcurrencyConflictException (409).
        await shoppingLists.SaveChangesAsync(cancellationToken);
        return ShoppingListDto.From(list);
    }
}
