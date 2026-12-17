using Cartly.Core.Aggregates.UserAggregate.Events;
using Cartly.Core.Aggregates.UserAggregate.Handlers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;

namespace Cartly.UnitTests.Core.UserAggregate;

public class UserRegisteredEventHandlerHandle
{
    private readonly FakeLogger<UserRegisteredEventHandler> _logger = new();

    [Fact]
    public async Task LogsTheNewUsersIdOnly()
    {
        var registered = new UserRegisteredDomainEvent(
            UserId.From(5),
            UserName.From("Ada Lovelace"),
            EmailAddress.Create("ada@example.com")
        );

        await new UserRegisteredEventHandler(_logger).Handle(
            registered,
            TestContext.Current.CancellationToken
        );

        var record = _logger.LatestRecord;
        record.Level.ShouldBe(LogLevel.Information);
        record.Message.ShouldBe("User 5 registered");
        record.StructuredState.ShouldNotBeNull();
        record
            .StructuredState.Where(pair => pair.Key != "{OriginalFormat}")
            .ShouldBe([new KeyValuePair<string, string?>("UserId", "5")]);
    }
}
