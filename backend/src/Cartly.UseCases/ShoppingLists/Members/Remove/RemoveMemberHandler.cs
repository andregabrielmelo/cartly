using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Members.Remove;

public class RemoveMemberHandler(
    ShoppingListDtoBuilder dtos,
    IRepository<ShoppingList> shoppingLists,
    ICurrentUser currentUser,
    IPersistenceSession session
) : ICommandHandler<RemoveMemberCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        RemoveMemberCommand command,
        CancellationToken cancellationToken
    ) =>
        ConcurrencyRetry.RunAsync<ShoppingListDto>(
            session,
            async ct =>
            {
                var userId = currentUser.Id;
                if (userId is null)
                {
                    return Result<ShoppingListDto>.Unauthorized();
                }
                var list = await shoppingLists.FirstOrDefaultAsync(
                    new ShoppingListByIdSpecification(command.ListId),
                    ct
                );
                // Someone not on the list never learns it exists.
                if (list is null || list.RoleOf(userId) is null)
                {
                    return Result<ShoppingListDto>.NotFound();
                }
                if (!list.IsOwnedBy(userId))
                {
                    return Result<ShoppingListDto>.Forbidden(
                        "Only the list's owner can remove people."
                    );
                }
                var removed = list.RemoveMember(command.UserId);
                if (!removed.IsSuccess)
                {
                    return removed;
                }
                await shoppingLists.SaveChangesAsync(ct);
                return await dtos.BuildAsync(list, ct);
            },
            cancellationToken
        );
}
