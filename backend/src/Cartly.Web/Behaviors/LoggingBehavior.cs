using System.Diagnostics;
using Ardalis.GuardClauses;
using Cartly.Web.Logging;

namespace Cartly.Web.Behaviors;

/// <summary>
/// Logs every command and query through the Mediator pipeline, by name only: requests carry
/// passwords, codes and personal data, and responses carry personal data, none of which belongs in
/// logs. Never log the request, the response or their properties here (<c>{@Request}</c>,
/// reflection over their properties): nothing redacts them.
/// </summary>
public class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger
) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger = logger;

    public async ValueTask<TResponse> Handle(
        TRequest request,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken
    )
    {
        Guard.Against.Null(request);

        LogMessages.HandlingRequest(_logger, typeof(TRequest).Name);

        var sw = Stopwatch.StartNew();

        var response = await next(request, cancellationToken);

        sw.Stop();

        LogMessages.HandledRequest(_logger, typeof(TRequest).Name, sw.ElapsedMilliseconds);

        return response;
    }
}
