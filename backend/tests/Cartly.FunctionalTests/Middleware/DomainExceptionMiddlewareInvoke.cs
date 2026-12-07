using System.Text.Json;
using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;
using Cartly.Core.Aggregates.ShoppingListAggregate.Exceptions;
using Cartly.Web.Middleware;
using Microsoft.AspNetCore.Http;

namespace Cartly.FunctionalTests.Middleware;

/// <summary>
/// A business rule an aggregate refused is answered as problem details (ADR 032): 409 for a rule,
/// 404 for something that isn't in the aggregate, with the exception's message as the detail.
/// Any other exception stays a 500.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class DomainExceptionMiddlewareInvoke(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task AnswersARefusedRuleWithConflictProblemDetails()
    {
        var context = NewContext();
        var middleware = new DomainExceptionMiddleware(_ => throw new TooManyItemsException());

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        var problem = await ReadProblem(context);
        problem.GetProperty("status").GetInt32().ShouldBe(409);
        problem.GetProperty("detail").GetString().ShouldBe(TooManyItemsException.DefaultMessage);
    }

    [Fact]
    public async Task AnswersAnUnusableInvitationWithNotFoundProblemDetails()
    {
        var context = NewContext();
        var middleware = new DomainExceptionMiddleware(_ =>
            throw new InvitationNotUsableException()
        );

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        var problem = await ReadProblem(context);
        problem
            .GetProperty("detail")
            .GetString()
            .ShouldBe(InvitationNotUsableException.DefaultMessage);
    }

    [Fact]
    public async Task AnswersAnItemNotOnTheListWithNotFoundProblemDetails()
    {
        var context = NewContext();
        var middleware = new DomainExceptionMiddleware(_ =>
            throw new ShoppingListItemNotFoundException()
        );

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        var problem = await ReadProblem(context);
        problem
            .GetProperty("detail")
            .GetString()
            .ShouldBe(ShoppingListItemNotFoundException.DefaultMessage);
    }

    [Fact]
    public async Task LetsAnyOtherExceptionThrough()
    {
        var context = NewContext();
        var middleware = new DomainExceptionMiddleware(_ =>
            throw new InvalidOperationException("not a rule")
        );

        await Should.ThrowAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));
    }

    private static async Task<JsonElement> ReadProblem(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        return await JsonSerializer.DeserializeAsync<JsonElement>(
            context.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken
        );
    }

    private DefaultHttpContext NewContext() =>
        new() { RequestServices = factory.Services, Response = { Body = new MemoryStream() } };
}
