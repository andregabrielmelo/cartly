namespace Cartly.Core.Exceptions;

/// <summary>
/// A save changed a row that another request changed (or deleted) after it was read, so
/// nothing was saved. Thrown by the repository for EF Core's optimistic concurrency check.
/// </summary>
public sealed class ConcurrencyConflictException(Exception inner)
    : Exception("The row was changed by another request since it was read.", inner);
