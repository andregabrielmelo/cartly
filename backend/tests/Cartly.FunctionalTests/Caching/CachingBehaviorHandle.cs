using Cartly.Infrastructure.Caching;
using Cartly.UseCases.Caching;
using Cartly.Web.Behaviors;
using Mediator;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cartly.FunctionalTests.Caching;

/// <summary>
/// <see cref="CachingBehavior{TMessage, TResponse}"/> over an in-memory HybridCache, with a
/// handler that counts its calls: a success is cached, an error is returned but never stored, and
/// callers joined to one failing fetch share its error. No Docker.
/// </summary>
public class CachingBehaviorHandle
{
    private static readonly Error Failure = Result.NotFound("Not found.");

    private readonly CachingBehavior<TestQuery, Result<int>> _behavior = new(
        new ServiceCollection()
            .AddHybridCache()
            .Services.BuildServiceProvider()
            .GetRequiredService<HybridCache>(),
        Options.Create(new CachingSettings()),
        NullLogger<CachingBehavior<TestQuery, Result<int>>>.Instance
    );

    private int _calls;

    private ValueTask<Result<int>> HandleAsync(
        MessageHandlerDelegate<TestQuery, Result<int>> next
    ) => _behavior.Handle(new TestQuery(), next, TestContext.Current.CancellationToken);

    private MessageHandlerDelegate<TestQuery, Result<int>> Returning(Result<int> result) =>
        (_, _) =>
        {
            Interlocked.Increment(ref _calls);
            return ValueTask.FromResult(result);
        };

    [Fact]
    public async Task RunsTheHandlerOnAMissAndNotOnAHit()
    {
        (await HandleAsync(Returning(7))).ShouldSucceed().ShouldBe(7);

        (await HandleAsync(Returning(8))).ShouldSucceed().ShouldBe(7);

        _calls.ShouldBe(1);
    }

    [Fact]
    public async Task ReturnsAnErrorWithoutStoringIt()
    {
        (await HandleAsync(Returning(Failure))).ShouldFailWith(Failure);

        (await HandleAsync(Returning(7))).ShouldSucceed().ShouldBe(7);

        _calls.ShouldBe(2);
    }

    [Fact]
    public async Task GivesCallersJoinedToAFailingFetchTheSameErrorFromOneCall()
    {
        var entered = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        MessageHandlerDelegate<TestQuery, Result<int>> slowFailure = async (_, _) =>
        {
            Interlocked.Increment(ref _calls);
            entered.SetResult();
            await release.Task;
            return Failure;
        };

        var first = HandleAsync(slowFailure).AsTask();
        await entered.Task;
        var second = HandleAsync(slowFailure).AsTask();
        release.SetResult();

        (await first).ShouldFailWith(Failure);
        (await second).ShouldFailWith(Failure);
        _calls.ShouldBe(1);
        (await HandleAsync(Returning(7))).ShouldSucceed().ShouldBe(7);
        _calls.ShouldBe(2);
    }

    public sealed record TestQuery : IQuery<Result<int>>, ICacheable
    {
        public string CacheKey => "CachingBehaviorHandle-TestQuery";

        public IReadOnlyCollection<string> CacheTags => [];
    }
}
