using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Concurrency;

/// <summary>
/// Runs a write and, when its save loses a race (<see cref="ConcurrencyConflictException"/>),
/// discards what it loaded and runs it again on fresh data. Only for intents that are safe to
/// apply again, such as adding an item with its id or checking an item: two people checking
/// different items at once both succeed. After the last attempt the result is a 409.
/// With one attempt it only turns the conflict into that 409, for writes the caller decided on
/// against a version they saw (list metadata and lifecycle).
/// </summary>
public static class ConcurrencyRetry
{
    public const int IntentAttempts = 3;

    public static async ValueTask<Result<T>> RunAsync<T>(
        IPersistenceSession session,
        Func<CancellationToken, Task<Result<T>>> attempt,
        CancellationToken cancellationToken,
        int maxAttempts = IntentAttempts
    )
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attempt);
        for (var attemptNumber = 1; ; attemptNumber++)
        {
            try
            {
                return await attempt(cancellationToken);
            }
            catch (ConcurrencyConflictException)
            {
                session.DiscardChanges();
                if (attemptNumber >= maxAttempts)
                {
                    return Result<T>.Conflict(ConcurrencyResults.Changed);
                }
            }
        }
    }
}
