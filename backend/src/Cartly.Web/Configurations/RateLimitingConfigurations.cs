using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Cartly.UseCases.Authorization;
using Cartly.Web.Settings;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Cartly.Web.Configurations;

/// <summary>
/// ASP.NET Core's rate limiter (not FastEndpoints' <c>Throttle</c>, which trusts a client-sent
/// header). A global limiter covers every request; <see cref="AuthenticationPolicy"/> adds a
/// stricter one to the auth endpoints. Partitions never come from a header a client chooses: a
/// signed-in caller counts against their session's user id, anyone else against their address,
/// which is taken from <c>X-Forwarded-For</c> only when a known proxy sent it. See ADR 014.
/// </summary>
public static class RateLimitingConfigurations
{
    /// <summary>The policy of sign-in, registration and the account email endpoints.</summary>
    public const string AuthenticationPolicy = "authentication";

    /// <summary>Creating, previewing and accepting list invitations, per signed-in user (ADR 021).</summary>
    public const string InvitationsPolicy = "invitations";

    /// <summary>Creating a guest account, per client address and hour (ADR 048).</summary>
    public const string GuestsPolicy = "guests";

    /// <summary>The length of the IPv6 prefix a client is counted by.</summary>
    public const int IPv6PrefixLength = 64;

    /// <summary>
    /// The address part of a client's partition. An IPv4 address (or one mapped into IPv6) counts
    /// on its own, but an IPv6 address counts by its /64 prefix: one subscriber usually gets a
    /// whole /64 and can pick any address in it, so counting addresses would let one client
    /// multiply its limit. No address at all is <c>unknown</c>.
    /// </summary>
    public static string AddressPartition(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, IPv6PrefixLength / 8, bytes.Length - IPv6PrefixLength / 8);
        return $"{new IPAddress(bytes)}/{IPv6PrefixLength}";
    }

    public static IServiceCollection AddRateLimitingConfigurations(
        this IServiceCollection services,
        ILogger<Program> logger
    )
    {
        services.AddRateLimiter(_ => { });
        services
            .AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitSettings>>(
                (options, settings) =>
                {
                    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(
                        context =>
                        {
                            // Authentication runs first, so a validated session's user id is known here.
                            var userId = context.User.FindFirst(AppClaimTypes.UserId)?.Value;
                            return userId is null
                                ? FixedWindow(
                                    $"ip:{AddressPartition(context.Connection.RemoteIpAddress)}",
                                    settings.Value.AnonymousPermitLimit
                                )
                                : FixedWindow(
                                    $"user:{userId}",
                                    settings.Value.AuthenticatedPermitLimit
                                );
                        }
                    );

                    options.AddPolicy(AuthenticationPolicy, context =>
                        FixedWindow(
                            $"auth:{AddressPartition(context.Connection.RemoteIpAddress)}",
                            settings.Value.AuthenticationPermitLimit
                        )
                    );

                    options.AddPolicy(InvitationsPolicy, context =>
                        FixedWindow(
                            $"invitations:{context.User.FindFirst(AppClaimTypes.UserId)?.Value ?? AddressPartition(context.Connection.RemoteIpAddress)}",
                            settings.Value.InvitationPermitLimit
                        )
                    );

                    options.AddPolicy(GuestsPolicy, context =>
                        FixedWindow(
                            $"guests:{AddressPartition(context.Connection.RemoteIpAddress)}",
                            settings.Value.GuestPermitLimit,
                            settings.Value.GuestWindow
                        )
                    );

                    options.OnRejected = async (rejected, cancellationToken) =>
                    {
                        if (
                            rejected.Lease.TryGetMetadata(
                                MetadataName.RetryAfter,
                                out var retryAfter
                            )
                        )
                        {
                            rejected.HttpContext.Response.Headers.RetryAfter = (
                                (int)Math.Ceiling(retryAfter.TotalSeconds)
                            ).ToString(CultureInfo.InvariantCulture);
                        }

                        await TypedResults
                            .Problem(
                                detail: "Too many requests. Try again later.",
                                statusCode: StatusCodes.Status429TooManyRequests
                            )
                            .ExecuteAsync(rejected.HttpContext);
                    };

                    RateLimitPartition<string> FixedWindow(
                        string partition,
                        int permitLimit,
                        TimeSpan? window = null
                    ) =>
                        RateLimitPartition.GetFixedWindowLimiter(
                            partition,
                            _ => new FixedWindowRateLimiterOptions
                            {
                                PermitLimit = permitLimit,
                                Window = window ?? settings.Value.Window,
                                QueueLimit = 0,
                            }
                        );
                }
            );

        services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersSettings>>(
                (options, settings) =>
                {
                    // Only the proxies and networks listed in settings, not ASP.NET Core's loopback
                    // default.
                    options.KnownProxies.Clear();
                    options.KnownIPNetworks.Clear();
                    foreach (var proxy in settings.Value.KnownProxies)
                    {
                        options.KnownProxies.Add(IPAddress.Parse(proxy));
                    }

                    foreach (var network in settings.Value.KnownNetworks)
                    {
                        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
                    }

                    // Every trusted hop, not only the last: in production the shared nginx sets the
                    // client's address, reaches the gateway through Docker's port mapping (from
                    // the Compose network's gateway address), and the gateway appends that peer.
                    // The walk stops at the first address that isn't trusted, so what a client
                    // wrote is never read.
                    options.ForwardLimit = null;

                    // With no known proxy at all, the middleware would trust every peer, so any
                    // client could pick its own address (and rate limit partition). Forward
                    // nothing then.
                    options.ForwardedHeaders =
                        options.KnownProxies.Count == 0 && options.KnownIPNetworks.Count == 0
                            ? ForwardedHeaders.None
                            : ForwardedHeaders.XForwardedFor
                                | ForwardedHeaders.XForwardedProto
                                // The prefix the proxy strips (/api), as PathBase, so the API
                                // reference links under it.
                                | ForwardedHeaders.XForwardedPrefix;
                }
            );

        logger.LogInformation("{Project} were configured", "Rate limiting and forwarded headers");
        return services;
    }
}
