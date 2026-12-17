using System.Security.Cryptography;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// Domain events are dispatched after a save, asynchronous or not. The fixture's dispatcher is a
/// substitute, one per scope, so each test checks what its own scope's save handed it.
/// </summary>
public class EventDispatchInterceptorSavedChanges(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private IDomainEventDispatcher Dispatcher =>
        Services.GetRequiredService<IDomainEventDispatcher>();

    [Fact]
    public async Task DispatchesAfterAnAsynchronousSave()
    {
        var invitation = await NewInvitationAsync();

        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        await Dispatcher
            .Received(1)
            .DispatchAndClearEvents(
                Arg.Is<IEnumerable<IHasDomainEvents>>(entities => entities.Single() == invitation)
            );
    }

    [Fact]
    public async Task DispatchesAfterASynchronousSave()
    {
        var invitation = await NewInvitationAsync();

        DbContext.SaveChanges();

        await Dispatcher
            .Received(1)
            .DispatchAndClearEvents(
                Arg.Is<IEnumerable<IHasDomainEvents>>(entities => entities.Single() == invitation)
            );
    }

    private async Task<ListInvitation> NewInvitationAsync()
    {
        var owner = NewUser();
        DbContext.Add(owner);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var list = ShoppingList.Create(
            owner.Id,
            ShoppingListName.From("Groceries"),
            Currency.BRL,
            null
        );
        DbContext.Add(list);
        await DbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        Dispatcher.ClearReceivedCalls();

        var invitation = ListInvitation.Create(
            "t0ken",
            RandomNumberGenerator.GetBytes(32),
            list.Id,
            owner.Id,
            null,
            null,
            null,
            DateTimeOffset.UtcNow
        );
        DbContext.Add(invitation);
        return invitation;
    }
}
