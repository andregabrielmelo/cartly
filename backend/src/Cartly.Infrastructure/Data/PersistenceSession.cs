using Cartly.UseCases.Interfaces;

namespace Cartly.Infrastructure.Data;

/// <summary>
/// <see cref="IPersistenceSession"/> over the request's <see cref="ApplicationDatabaseContext"/>,
/// which the repositories share: discarding clears its change tracker, so the next load reads
/// fresh rows.
/// </summary>
public class PersistenceSession(ApplicationDatabaseContext dbContext) : IPersistenceSession
{
    private readonly ApplicationDatabaseContext _dbContext = dbContext;

    public void DiscardChanges() => _dbContext.ChangeTracker.Clear();
}
