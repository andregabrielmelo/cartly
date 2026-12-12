using System.Text.Json;
using Cartly.Web.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Cartly.FunctionalTests;

/// <summary>
/// <see cref="Web.Extensions.ResultExtensions.ToProblem"/> on its own, for every <see cref="ErrorType"/>,
/// including ones no current endpoint produces. Writes each response into a bare HttpContext; no
/// Docker.
/// </summary>
public class ResultExtensionsToProblem
{
    private const string Description = "The use case's description.";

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

    public static TheoryData<ErrorType, int> StatusCodes() =>
        new()
        {
            { ErrorType.Validation, 400 },
            { ErrorType.Unauthorized, 401 },
            { ErrorType.Forbidden, 403 },
            { ErrorType.NotFound, 404 },
            { ErrorType.Conflict, 409 },
            { ErrorType.PreconditionFailed, 412 },
            { ErrorType.Unavailable, 503 },
            { ErrorType.Unexpected, 500 },
        };

    private static Error ErrorOf(ErrorType type, string description) =>
        type switch
        {
            ErrorType.Validation => Error.Validation("Test.Code", description),
            ErrorType.Unauthorized => Error.Unauthorized("Test.Code", description),
            ErrorType.Forbidden => Error.Forbidden("Test.Code", description),
            ErrorType.NotFound => Error.NotFound("Test.Code", description),
            ErrorType.Conflict => Error.Conflict("Test.Code", description),
            ErrorType.PreconditionFailed => Error.PreconditionFailed("Test.Code", description),
            ErrorType.Unavailable => Error.Unavailable("Test.Code", description),
            ErrorType.Unexpected => Error.Unexpected("Test.Code", description),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

    [Fact]
    public void CoversEveryErrorType() =>
        StatusCodes()
            .Select(row => row.Data.Item1)
            .ShouldBe(Enum.GetValues<ErrorType>(), ignoreOrder: true);

    [Theory]
    [MemberData(nameof(StatusCodes))]
    public async Task MapsAnErrorToItsStatusCodeWithItsCodeAndATraceId(ErrorType type, int expected)
    {
        var (status, body) = await ExecuteAsync(ErrorOf(type, Description).ToProblem());

        status.ShouldBe(expected);
        body.GetProperty("status").GetInt32().ShouldBe(expected);
        body.GetProperty("code").GetString().ShouldBe("Test.Code");
        body.TryGetProperty("traceId", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.Unauthorized)]
    [InlineData(ErrorType.Forbidden)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.PreconditionFailed)]
    public async Task PassesOnTheUseCasesDescriptionAsTheDetail(ErrorType type)
    {
        var (_, body) = await ExecuteAsync(ErrorOf(type, Description).ToProblem());

        body.GetProperty("detail").GetString().ShouldBe(Description);
    }

    [Theory]
    [InlineData(ErrorType.Unexpected)]
    [InlineData(ErrorType.Unavailable)]
    public async Task NeverEchoesTheDescriptionOfInternalFailures(ErrorType type)
    {
        const string Internal = "SELECT * FROM users failed: password=hunter2";

        var (_, body) = await ExecuteAsync(ErrorOf(type, Internal).ToProblem());

        body.GetRawText().ShouldNotContain("hunter2");
    }

    [Fact]
    public async Task MapsTheResultsOfAnEndpoint()
    {
        Result<int> found = 7;
        Result<int> missing = Error.NotFound("Test.Code", Description);
        Result done = Success.Instance;

        found.ToOkResult(value => value * 2).Result.ShouldBeOfType<Ok<int>>().Value.ShouldBe(14);
        var (status, _) = await ExecuteAsync(
            missing.ToOkResult(value => value).Result.ShouldBeOfType<ProblemHttpResult>()
        );
        status.ShouldBe(404);
        done.ToNoContentResult().Result.ShouldBeOfType<NoContent>();
    }
}
