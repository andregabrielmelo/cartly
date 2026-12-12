namespace Cartly.UseCases.Concurrency;

/// <summary>
/// The errors of optimistic concurrency (ADRs 020 and 024). A stale <c>If-Match</c> is
/// <see cref="StaleVersion"/> (412); a save that lost a race is <see cref="Changed"/> (409), which
/// Web's <c>ConcurrencyConflictMiddleware</c> answers.
/// </summary>
public static class ConcurrencyErrors
{
    public static readonly Error StaleVersion = Result.PreconditionFailed(
        ErrorCodes.ConcurrencyPreconditionFailed,
        "The list has changed since you loaded it. Load it again and retry."
    );

    public static readonly Error Changed = Result.Conflict(
        ErrorCodes.ConcurrencyConflict,
        "The list was changed by someone else at the same time. Load it again and retry."
    );

    /// <summary>Whether the caller's expected version (from <c>If-Match</c>) allows the write.</summary>
    public static bool Matches(int? expectedVersion, IHasOptimisticLock aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        return expectedVersion is null || expectedVersion == aggregate.Version;
    }
}
