using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using RatCache.Web.Controllers;

namespace RatCache.Web.Services;

// NFR-3.6: anonymous paste creation is limited to 10 per minute per client IP.
// Uses ASP.NET's built-in rate limiter (Microsoft.AspNetCore.RateLimiting).
//
// It is a global limiter that only counts two requests, and only when nobody is signed in:
//   - POST /api/pastes  (the API and the CLI)
//   - POST /            (the web form on the home page, which posts to its own URL)
// Everything else, and every signed-in user, gets "no limit". Signed-in users are not limited
// by NFR-3.6, which says "for anonymous users".
//
// Needs the real client IP. Behind the reverse proxy that comes from UseForwardedHeaders
// in Program.cs; without it every visitor would share the proxy's IP and one bucket.
public static class AnonymousPasteRateLimit
{
    public const int DefaultPermitLimit = 10;
    public const int DefaultWindowSeconds = 60;
    private const int SegmentsPerWindow = 6; // sliding window: the limit is checked over the last minute, not per clock minute

    public static IServiceCollection AddAnonymousPasteRateLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        // Configured with IConfiguration at first use (not while building services), so the limit can be
        // changed with a setting, e.g. RatCache__RateLimit__AnonymousPastesPerWindow. Tests raise it.
        services.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((options, config) =>
        {
            var permitLimit = config.GetValue("RatCache:RateLimit:AnonymousPastesPerWindow", DefaultPermitLimit);
            var windowSeconds = config.GetValue("RatCache:RateLimit:WindowSeconds", DefaultWindowSeconds);

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            {
                if (!IsAnonymousPasteCreation(ctx))
                    return RateLimitPartition.GetNoLimiter("not-limited");

                return RateLimitPartition.GetSlidingWindowLimiter(ClientKey(ctx), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    SegmentsPerWindow = SegmentsPerWindow,
                    QueueLimit = 0, // over the limit: reject right away, don't make the client wait
                });
            });
            options.OnRejected = (context, ct) => OnRejectedAsync(context, windowSeconds, ct);
        });
        return services;
    }

    private static bool IsAnonymousPasteCreation(HttpContext ctx)
    {
        if (!HttpMethods.IsPost(ctx.Request.Method)) return false;
        if (ctx.User.GetUserId() is not null) return false;

        var path = ctx.Request.Path;
        return path == "/"
            || path.Equals("/api/pastes", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/pastes/", StringComparison.OrdinalIgnoreCase);
    }

    // One bucket per client. An IPv6 user can pick any address in their /64, so IPv6 clients
    // are grouped by /64; otherwise one person could dodge the limit by rotating addresses.
    private static string ClientKey(HttpContext ctx)
    {
        var ip = ctx.Connection.RemoteIpAddress;
        if (ip is null) return "unknown";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return ip.ToString();

        var bytes = ip.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString() + "/64";
    }

    private static async ValueTask OnRejectedAsync(OnRejectedContext context, int windowSeconds, CancellationToken ct)
    {
        var response = context.HttpContext.Response;
        // The sliding-window limiter doesn't say when a permit frees up (only the fixed-window and
        // token-bucket limiters attach RetryAfter). Fall back to the whole window: by then every
        // counted paste has slid out, so the client is guaranteed to get through.
        var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)Math.Ceiling(retryAfter.TotalSeconds)
            : windowSeconds;
        response.Headers.RetryAfter = Math.Max(1, seconds).ToString(System.Globalization.CultureInfo.InvariantCulture);

        const string message = "Too many pastes. Wait a minute and try again, or sign in.";
        if (response.StatusCode != StatusCodes.Status429TooManyRequests)
            response.StatusCode = StatusCodes.Status429TooManyRequests;

        if (context.HttpContext.Request.Path.StartsWithSegments("/api"))
        {
            // NFR-4.1: same JSON error shape as every other API error.
            await ApiErrors.WriteAsync(response, StatusCodes.Status429TooManyRequests, "rate_limited", message);
            return;
        }

        // Web form. Writing a body (with a content type) stops the "not found" page from replacing it.
        response.ContentType = "text/plain; charset=utf-8";
        await response.WriteAsync(message, ct);
    }
}
