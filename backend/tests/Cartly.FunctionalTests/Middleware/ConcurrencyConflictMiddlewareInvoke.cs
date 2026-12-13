using System.Text.Json;
using Cartly.Core.Exceptions;
using Cartly.Web.Middleware;
using Microsoft.AspNetCore.Http;

namespace Cartly.FunctionalTests.Middleware;

/// <summary>
/// A write that lost a race is 409 (ADR 020). The middleware handles only that exception, so a
/// stale If-Match stays the use case's 412 and anything else stays a 500.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ConcurrencyConflictMiddlewareInvoke(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task AnswersALostRaceWithConflictProblemDetails()
    {
        var context = NewContext();
        var middleware = new ConcurrencyConflictMiddleware(_ =>
            throw new ConcurrencyConflictException(new InvalidOperationException("raced"))
        );

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<JsonElement>(
            context.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken
        );
        problem.GetProperty("status").GetInt32().ShouldBe(409);
    }

    [Fact]
    public async Task LetsAnyOtherExceptionThrough()
    {
        var context = NewContext();
        var middleware = new ConcurrencyConflictMiddleware(_ =>
            throw new InvalidOperationException("not a race")
        );

        await Should.ThrowAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));
    }

    private DefaultHttpContext NewContext() =>
        new() { RequestServices = factory.Services, Response = { Body = new MemoryStream() } };
}
