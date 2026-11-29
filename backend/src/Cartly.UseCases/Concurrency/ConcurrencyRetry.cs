using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Concurrency;

/// <summary>
/// Runs a write and, when its save loses a race (<see cref="ConcurrencyConflictException"/>),
/// discards what it loaded and runs it again on fresh data, up to <see cref="Attempts"/> times.
/// Only for intents that are safe to apply again, such as adding an item with its id or checking
/// an item: two people checking different items at once both succeed. If the last attempt also
/// loses, the exception goes on, and Web answers 409 (ADR 020). Writes the caller decided on
/// against a version they saw (list metadata and lifecycle) don't retry at all.
/// </summary>
public static class ConcurrencyRetry
{
    public const int Attempts = 3;

    public static async ValueTask<Result<T>> RunAsync<T>(
        IPersistenceSession session,
        Func<CancellationToken, Task<Result<T>>> attempt,
        CancellationToken cancellationToken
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
            catch (ConcurrencyConflictException) when (attemptNumber < Attempts)
            {
                session.DiscardChanges();
            }
        }
    }
}
