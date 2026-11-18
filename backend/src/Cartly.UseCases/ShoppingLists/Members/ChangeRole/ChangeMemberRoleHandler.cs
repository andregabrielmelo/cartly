using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Members.ChangeRole;

public class ChangeMemberRoleHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    TimeProvider time
) : ICommandHandler<ChangeMemberRoleCommand, Result<ShoppingListDto>>
{
    public ValueTask<Result<ShoppingListDto>> Handle(
        ChangeMemberRoleCommand command,
        CancellationToken cancellationToken
    ) =>
        ConcurrencyRetry.RunAsync<ShoppingListDto>(
            session,
            async ct =>
            {
                var loaded = await access.LoadAsync(command.ListId, ShoppingListAction.Manage, ct);
                if (!loaded.IsSuccess)
                {
                    return loaded.Failed<ShoppingListDto>();
                }
                var changed = loaded.Value.ChangeMemberRole(
                    command.UserId,
                    command.Role,
                    time.GetUtcNow()
                );
                if (!changed.IsSuccess)
                {
                    return changed.Failed<ShoppingListDto>();
                }
                await repository.SaveChangesAsync(ct);
                return await dtos.BuildAsync(loaded.Value, ct);
            },
            cancellationToken
        );
}
