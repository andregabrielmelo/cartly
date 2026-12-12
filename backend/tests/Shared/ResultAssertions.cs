namespace Cartly.Tests;

/// <summary>
/// Shouldly-style assertions on the union results: a success returns its value, so a test goes on
/// with it, and a failure returns its <see cref="Error"/>, so a test can check its code.
/// </summary>
public static class ResultAssertions
{
    public static T ShouldSucceed<T>(this Result<T> result) =>
        result.TryGetValue(out var value, out var error)
            ? value
            : throw new ShouldAssertException(
                $"Expected a success, but got {error.Type} {error.Code}: {error.Description}"
            );

    public static void ShouldSucceed(this Result result)
    {
        if (result.Value is Error error)
        {
            throw new ShouldAssertException(
                $"Expected a success, but got {error.Type} {error.Code}: {error.Description}"
            );
        }
        result.Value.ShouldBe(Success.Instance);
    }

    public static Error ShouldFail<T>(this Result<T> result) =>
        result.Value as Error
        ?? throw new ShouldAssertException(
            $"Expected an error, but got {result.Value ?? "nothing"}"
        );

    public static Error ShouldFail(this Result result) =>
        result.Value as Error
        ?? throw new ShouldAssertException(
            $"Expected an error, but got {result.Value ?? "nothing"}"
        );

    public static Error ShouldFailWith<T>(this Result<T> result, ErrorType type)
    {
        var error = result.ShouldFail();
        error.Type.ShouldBe(type, error.Description);
        return error;
    }

    public static Error ShouldFailWith(this Result result, ErrorType type)
    {
        var error = result.ShouldFail();
        error.Type.ShouldBe(type, error.Description);
        return error;
    }

    public static Error ShouldFailWith<T>(this Result<T> result, Error expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var error = result.ShouldFail();
        error.ShouldBe(expected);
        return error;
    }

    public static Error ShouldFailWith(this Result result, Error expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        var error = result.ShouldFail();
        error.ShouldBe(expected);
        return error;
    }
}
