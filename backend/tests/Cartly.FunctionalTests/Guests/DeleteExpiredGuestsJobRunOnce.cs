using Cartly.Infrastructure.Data;
using Cartly.Infrastructure.Jobs;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using static Cartly.FunctionalTests.User.UserMe;

namespace Cartly.FunctionalTests.Guests;

/// <summary>The hourly cleanup of guest accounts, run once on the real host (ADR 048).</summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class DeleteExpiredGuestsJobRunOnce(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<UserId> NewGuestAsync()
    {
        var session = new TestSession(factory);
        (await session.SignInAsGuestAsync()).EnsureSuccessStatusCode();
        return UserId.From((await session.Client.GetAndDeserializeAsync<MeBody>("/users/me")).Id);
    }

    // The database stamps a profile's creation (now()), not the app's clock, so moving
    // factory.Time can't age one: the test moves its creation back instead.
    private async Task CreatedLongAgoAsync(UserId userId)
    {
        using var scope = factory.Services.CreateScope();
        var age = GuestConstants.Lifetime + TimeSpan.FromHours(1);
        await scope
            .ServiceProvider.GetRequiredService<ApplicationDatabaseContext>()
            .Database.ExecuteSqlAsync(
                $"UPDATE users SET created_at_utc = now() - {age} WHERE id = {userId.Value}",
                Cancellation
            );
    }

    private async Task<bool> ExistsAsync(UserId userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope
            .ServiceProvider.GetRequiredService<IIdentityService>()
            .GetUserAsync(userId, Cancellation)
            is not null;
    }

    private Task RunOnceAsync() =>
        factory
            .Services.GetServices<IHostedService>()
            .OfType<DeleteExpiredGuestsJob>()
            .Single()
            .RunOnceAsync(Cancellation);

    [Fact]
    public async Task DeletesTheGuestsOlderThanTheirLifetimeOnly()
    {
        var expired = await NewGuestAsync();
        var fresh = await NewGuestAsync();
        await CreatedLongAgoAsync(expired);

        await RunOnceAsync();

        (await ExistsAsync(expired)).ShouldBeFalse();
        (await ExistsAsync(fresh)).ShouldBeTrue();
    }
}
