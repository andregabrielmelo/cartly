using Ardalis.Specification.EntityFrameworkCore;

namespace Cartly.Infrastructure.Data;

/// <summary>
/// The Ardalis.Specification repository over <see cref="ApplicationDatabaseContext"/>. A save that
/// loses a race throws EF Core's <c>DbUpdateConcurrencyException</c>, which Web answers with 409
/// (<c>ConcurrencyConflictMiddleware</c>); any other save failure is a 500.
/// </summary>
public class EntityFrameworkRepository<T>(ApplicationDatabaseContext dbContext)
    : RepositoryBase<T>(dbContext),
        IReadRepository<T>,
        IRepository<T>
    where T : class, IAggregateRoot;
