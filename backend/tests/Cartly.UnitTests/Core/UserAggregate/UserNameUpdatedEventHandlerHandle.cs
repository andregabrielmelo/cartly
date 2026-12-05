using Cartly.Core.Aggregates.UserAggregate.Events;
using Cartly.Core.Aggregates.UserAggregate.Handlers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Cartly.UnitTests.Core.UserAggregate;

public class UserNameUpdatedEventHandlerHandle
{
    private readonly FakeLogger<UserNameUpdatedEventHandler> _logger = new();

    [Fact]
    public async Task LogsTheUsersIdButNotTheirName()
    {
        var updated = new UserNameUpdatedEvent(UserId.From(5), UserName.From("Grace Hopper"));

        await new UserNameUpdatedEventHandler(_logger).Handle(
            updated,
            TestContext.Current.CancellationToken
        );

        var record = _logger.LatestRecord;
        record.Level.ShouldBe(LogLevel.Information);
        record.Message.ShouldBe("User 5's name was updated");
        record.StructuredState.ShouldNotBeNull();
        record
            .StructuredState.Where(pair => pair.Key != "{OriginalFormat}")
            .ShouldBe([new KeyValuePair<string, string?>("UserId", "5")]);
    }
}
