using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListItems.Add;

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
            return ShoppingListErrors.NotFound;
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
            var created = Quantity.Create(
                command.Quantity.Value,
                command.Unit ?? MeasurementUnit.Piece
            );
            if (!created.IsSuccess)
            {
                return created.Error;
            }
            quantity = created.GetValue();
        }

        // The unit price is always in the list's currency.
        Money? unitPrice = null;
        if (command.UnitPrice is not null)
        {
            var created = Money.Create(command.UnitPrice.Value, list.Currency);
            if (!created.IsSuccess)
            {
                return created.Error;
            }
            unitPrice = created.GetValue();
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
