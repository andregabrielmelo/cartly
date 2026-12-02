using System.Text.Json;
using Ardalis.Result;
using Cartly.Web.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Cartly.FunctionalTests;

/// <summary>
/// <see cref="Cartly.Web.Extensions.ResultExtensions.ToProblem"/> on its own, for every result status, including ones
/// no current endpoint produces. Writes each response into a bare HttpContext; no Docker.
/// </summary>
public class ResultExtensionsToProblem
{
    private static async Task<(int Status, JsonElement Body)> ExecuteAsync(
        ProblemHttpResult httpResult
    )
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddProblemDetails()
            .BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();

        await httpResult.ExecuteAsync(context);

        context.Response.Body.Position = 0;
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        return (context.Response.StatusCode, body);
    }

    public static TheoryData<Result, int> StatusCodes() =>
        new()
        {
            { Result.Unauthorized(), 401 },
            { Result.Forbidden(), 403 },
            { Result.NotFound(), 404 },
            { Result.Conflict(), 409 },
            { Result.Unavailable(), 503 },
            { Result.Error(), 500 },
            { Result.CriticalError(), 500 },
        };

    [Theory]
    [MemberData(nameof(StatusCodes))]
    public async Task MapsAFailedResultToItsStatusCodeWithATraceId(Result result, int expected)
    {
        var (status, body) = await ExecuteAsync(result.ToProblem());

        Assert.Equal(expected, status);
        Assert.Equal(expected, body.GetProperty("status").GetInt32());
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task ListsInvalidResultErrorsByCamelCaseField()
    {
        var result = Result.Invalid(
            new ValidationError("PhoneNumber", "Invalid phone number"),
            new ValidationError("PhoneNumber", "Too long"),
            new ValidationError("Name", "Required")
        );

        var (status, body) = await ExecuteAsync(result.ToProblem());

        Assert.Equal(400, status);
        var errors = body.GetProperty("errors");
        Assert.Equal(
            ["Invalid phone number", "Too long"],
            errors.GetProperty("phoneNumber").EnumerateArray().Select(e => e.GetString())
        );
        Assert.Equal("Required", errors.GetProperty("name")[0].GetString());
    }

    [Theory]
    [InlineData(ResultStatus.Error)]
    [InlineData(ResultStatus.CriticalError)]
    [InlineData(ResultStatus.Unavailable)]
    public async Task NeverEchoesTheMessagesOfInternalFailures(ResultStatus status)
    {
        const string Internal = "SELECT * FROM users failed: password=hunter2";
        var result = status switch
        {
            ResultStatus.Error => Result.Error(Internal),
            ResultStatus.CriticalError => Result.CriticalError(Internal),
            _ => Result.Unavailable(Internal),
        };

        var (_, body) = await ExecuteAsync(result.ToProblem());

        Assert.DoesNotContain("hunter2", body.GetRawText());
    }

    [Fact]
    public async Task PassesOnTheUseCaseMessageOfConflictAndNotFound()
    {
        var (_, conflict) = await ExecuteAsync(Result.Conflict("Name already taken").ToProblem());
        var (_, notFound) = await ExecuteAsync(Result.NotFound("No such job").ToProblem());

        Assert.Equal("Name already taken", conflict.GetProperty("detail").GetString());
        Assert.Equal("No such job", notFound.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task PassesOnTheUseCaseMessageOfUnauthorized()
    {
        var (_, withMessage) = await ExecuteAsync(
            Result.Unauthorized("Wrong password").ToProblem()
        );
        var (_, without) = await ExecuteAsync(Result.Unauthorized().ToProblem());

        Assert.Equal("Wrong password", withMessage.GetProperty("detail").GetString());
        Assert.False(
            without.TryGetProperty("detail", out var detail) && detail.GetString() is not null
        );
    }

    [Fact]
    public void ThrowsGivenASuccessfulResult() =>
        Assert.Throws<InvalidOperationException>(() => Result.Success().ToProblem());
}
