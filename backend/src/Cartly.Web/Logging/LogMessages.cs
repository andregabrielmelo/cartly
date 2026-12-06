namespace Cartly.Web.Logging;

/// <summary>
/// Web's source-generated log messages, for its hot paths only: what runs on every request or
/// query (ADR 028). Everything else logs with plain <c>ILogger</c> calls. Event ids 5000-5999.
/// </summary>
internal static partial class LogMessages
{
    [LoggerMessage(
        EventId = 5001,
        Level = LogLevel.Information,
        Message = "Handling {RequestName}"
    )]
    public static partial void HandlingRequest(ILogger logger, string requestName);

    [LoggerMessage(
        EventId = 5002,
        Level = LogLevel.Information,
        Message = "Handled {RequestName} in {ElapsedMilliseconds} ms"
    )]
    public static partial void HandledRequest(
        ILogger logger,
        string requestName,
        long elapsedMilliseconds
    );

    [LoggerMessage(EventId = 5003, Level = LogLevel.Debug, Message = "Cache miss for {CacheKey}")]
    public static partial void CacheMiss(ILogger logger, string cacheKey);
}
