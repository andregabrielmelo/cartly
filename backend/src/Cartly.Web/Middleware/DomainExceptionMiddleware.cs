using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using Cartly.Core.Errors;
using Cartly.SharedKernel;

namespace Cartly.Web.Middleware;

/// <summary>
/// Answers a business rule an aggregate refused (a <see cref="DomainException"/>, ADR 032) with
/// problem details shaped like every other refusal: 404 Not Found for the exceptions that name
/// something not in the aggregate (<see cref="ShoppingListItemNotFoundException"/>,
/// <see cref="InvitationNotUsableException"/>; add a new one here), 409 Conflict for any other. The exception's message is
/// written for the user and becomes the <c>detail</c>. It's an expected outcome, so nothing is
/// logged; anything else goes on to the exception handler and is a 500.
/// </summary>
public sealed class DomainExceptionMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            await _next(context);
        }
        catch (DomainException exception) when (!context.Response.HasStarted)
        {
            var error = exception
                is ShoppingListItemNotFoundException
                    or InvitationNotUsableException
                ? Result.NotFound(ErrorCodes.DomainNotFound, exception.Message)
                : Result.Conflict(ErrorCodes.DomainRuleRefused, exception.Message);
            await error.ToProblem().ExecuteAsync(context);
        }
    }
}
