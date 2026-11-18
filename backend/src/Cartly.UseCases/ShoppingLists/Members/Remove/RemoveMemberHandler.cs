using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Concurrency;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.ShoppingLists.Members.Remove;

public class RemoveMemberHandler(
    ShoppingListDtoBuilder dtos,
    ShoppingListAccess access,
    IRepository<ShoppingList> repository,
    IPersistenceSession session,
    TimeProvider time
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
                var loaded = await access.LoadAsync(command.ListId, ShoppingListAction.Manage, ct);
                if (!loaded.IsSuccess)
                {
                    return loaded.Failed<ShoppingListDto>();
                }
                var removed = loaded.Value.RemoveMember(command.UserId, time.GetUtcNow());
                if (!removed.IsSuccess)
                {
                    return removed.Failed<ShoppingListDto>();
                }
                await repository.SaveChangesAsync(ct);
                return await dtos.BuildAsync(loaded.Value, ct);
            },
            cancellationToken
        );
}
