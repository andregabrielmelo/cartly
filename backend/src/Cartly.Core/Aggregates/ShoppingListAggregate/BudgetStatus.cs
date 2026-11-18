using Ardalis.SmartEnum;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>How a list's planned total compares with its budget. It only ever warns.</summary>
public sealed class BudgetStatus : SmartEnum<BudgetStatus>
{
    /// <summary>The share of the budget from which the status is <see cref="Near"/>.</summary>
    public const decimal NearThreshold = 0.9m;

    public static readonly BudgetStatus NoBudget = new(nameof(NoBudget), 1);

    /// <summary>There is a budget, but no item has a price yet.</summary>
    public static readonly BudgetStatus Unknown = new(nameof(Unknown), 2);
    public static readonly BudgetStatus Under = new(nameof(Under), 3);
    public static readonly BudgetStatus Near = new(nameof(Near), 4);
    public static readonly BudgetStatus Over = new(nameof(Over), 5);

    private BudgetStatus(string name, int value)
        : base(name, value) { }

    public static BudgetStatus For(Money? budget, Money plannedTotal, int pricedItemCount)
    {
        if (budget is null)
        {
            return NoBudget;
        }
        if (pricedItemCount == 0)
        {
            return Unknown;
        }
        if (plannedTotal.Amount > budget.Amount)
        {
            return Over;
        }
        return plannedTotal.Amount >= budget.Amount * NearThreshold ? Near : Under;
    }
}
