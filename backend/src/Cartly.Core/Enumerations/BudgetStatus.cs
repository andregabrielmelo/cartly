namespace Cartly.Core.Enumerations;

/// <summary>How a list's planned total compares with its budget. It only ever warns. Stored by name.</summary>
public enum BudgetStatus
{
    NoBudget = 1,

    /// <summary>There is a budget, but no item has a price yet.</summary>
    Unknown = 2,
    Under = 3,
    Near = 4,
    Over = 5,
}

// TODO: Maybe this shoulkd belong to the aggreagate or a service
public static class BudgetStatusExtensions
{
    extension(BudgetStatus)
    {
        /// <summary>The share of the budget from which the status is <see cref="BudgetStatus.Near"/>.</summary>
        public static decimal NearThreshold => 0.9m;

        public static BudgetStatus For(Money? budget, Money plannedTotal, int pricedItemCount)
        {
            if (budget is null)
            {
                return BudgetStatus.NoBudget;
            }
            if (pricedItemCount == 0)
            {
                return BudgetStatus.Unknown;
            }
            if (plannedTotal.Amount > budget.Amount)
            {
                return BudgetStatus.Over;
            }
            return plannedTotal.Amount >= budget.Amount * BudgetStatus.NearThreshold
                ? BudgetStatus.Near
                : BudgetStatus.Under;
        }
    }
}
