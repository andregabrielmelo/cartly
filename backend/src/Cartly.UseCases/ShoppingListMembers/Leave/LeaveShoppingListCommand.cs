using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingListMembers.Leave;

/// <summary>The caller leaves a list shared with them. An owner deletes the list instead.</summary>
public record LeaveShoppingListCommand(ShoppingListId ListId) : ICommand<Result>;
