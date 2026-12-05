namespace Cartly.UseCases.Concurrency;

/// <summary>
/// The results of optimistic concurrency (ADRs 020 and 024). A stale <c>If-Match</c> is an
/// <c>Error</c> carrying <see cref="PreconditionFailed"/>, which Web maps to 412; a save that
/// lost a race is a <c>Conflict</c> (409).
/// </summary>
public static class ConcurrencyResults
{
    /// <summary>The error code Web turns into 412 Precondition Failed.</summary>
    public const string PreconditionFailed = "Concurrency.PreconditionFailed";

    public const string Changed =
        "The list was changed by someone else at the same time. Load it again and retry.";

    /// <summary>Whether the caller's expected version (from <c>If-Match</c>) allows the write.</summary>
    public static bool Matches(int? expectedVersion, IHasOptimisticLock aggregate)
    {
        ArgumentNullException.ThrowIfNull(aggregate);
        return expectedVersion is null || expectedVersion == aggregate.Version;
    }

    public static Result<T> StaleVersion<T>() => Result<T>.Error(PreconditionFailed);

    public static Result StaleVersion() => Result.Error(PreconditionFailed);
}
