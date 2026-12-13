using Cartly.UseCases.Concurrency;
using Microsoft.EntityFrameworkCore;

namespace Cartly.Web.Middleware;

/// <summary>
/// Answers a write that lost a race to another write (EF Core's
/// <see cref="DbUpdateConcurrencyException"/>, thrown by the save) with 409 Conflict, as problem details shaped like every other 409 (ADR 020). Only that
/// exception: anything else goes on to the exception handler and is a 500. A stale
/// <c>If-Match</c> is a different thing, 412, and never comes through here: the use case checks it
/// before changing anything.
/// </summary>
public sealed class ConcurrencyConflictMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            await _next(context);
        }
        catch (DbUpdateConcurrencyException) when (!context.Response.HasStarted)
        {
            await ConcurrencyErrors.Changed.ToProblem().ExecuteAsync(context);
        }
    }
}
