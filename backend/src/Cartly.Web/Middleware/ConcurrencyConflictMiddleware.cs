using Cartly.SharedKernel;
using Cartly.UseCases.Concurrency;
using Cartly.Web.Extensions;

namespace Cartly.Web.Middleware;

/// <summary>
/// Answers a write that lost a race to another write (<see cref="ConcurrencyConflictException"/>)
/// with 409 Conflict, as problem details shaped like every other 409 (ADR 020). Only that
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
        catch (ConcurrencyConflictException) when (!context.Response.HasStarted)
        {
            await Result.Conflict(ConcurrencyResults.Changed).ToProblem().ExecuteAsync(context);
        }
    }
}
