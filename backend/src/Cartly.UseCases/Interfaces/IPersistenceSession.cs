namespace Cartly.UseCases.Interfaces;

/// <summary>
/// The request's unit of work, for what <see cref="Cartly.SharedKernel.IRepository{T}"/> can't
/// do: forgetting every loaded and changed entity, so a use case can reload and try again after
/// a concurrency conflict (<see cref="Concurrency.ConcurrencyRetry"/>). Implemented in
/// Infrastructure over the request's DbContext.
/// </summary>
public interface IPersistenceSession
{
    void DiscardChanges();
}
