using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Options;

namespace Cartly.UseCases.ShoppingLists.Create;

public class CreateShoppingListHandler(
    ShoppingListDtoBuilder dtos,
    IRepository<ShoppingList> repository,
    ICurrentUser currentUser,
    IOptions<ShoppingListSettings> settings
) : ICommandHandler<CreateShoppingListCommand, Result<ShoppingListDto>>
{
    public async ValueTask<Result<ShoppingListDto>> Handle(
        CreateShoppingListCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result<ShoppingListDto>.Unauthorized();
        }
        var ownerId = currentUser.Id.Value;
        var currency = command.Currency ?? Currency.FromName(settings.Value.DefaultCurrency);
        var list = ShoppingList.Create(
            ownerId,
            command.Name,
            currency,
            command.Store,
            command.Budget
        );
        if (!list.IsSuccess)
        {
            return list.Failed<ShoppingListDto>();
        }
        await repository.AddAsync(list.Value, cancellationToken);
        return await dtos.BuildAsync(list.Value, cancellationToken);
    }
}
