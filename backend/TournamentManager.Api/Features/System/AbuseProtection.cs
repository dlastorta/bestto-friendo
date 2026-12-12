using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http.Features;
using TournamentManager.Api.Features.Finance;
using TournamentManager.Application.Features.Finance;

namespace TournamentManager.Api.Features.System;

public sealed class AbuseProtectionOptions
{
    public int RequestsPerMinute { get; set; } = 3000;
    public int ConcurrentRequests { get; set; } = 32;
    public int UserRequestsPerMinute { get; set; } = 300;
    public int AnonymousRequestsPerMinute { get; set; } = 120;
    public int WritesPerMinute { get; set; } = 60;
    public int ExpensiveRequestsPerMinute { get; set; } = 12;
    public int EmailsPerMinute { get; set; } = 5;
    public int AccountRequestsPerMinute { get; set; } = 20;
    public long MaxRequestBodyBytes { get; set; } = 1_048_576;
}

public static class AbuseProtection
{
    public static void Configure(WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<AbuseProtectionOptions>().BindConfiguration("AbuseProtection")
            .Validate(o => o.RequestsPerMinute > 0 && o.ConcurrentRequests > 0 &&
                o.UserRequestsPerMinute > 0 && o.AnonymousRequestsPerMinute > 0 &&
                o.WritesPerMinute > 0 && o.ExpensiveRequestsPerMinute > 0 &&
                o.EmailsPerMinute > 0 && o.AccountRequestsPerMinute > 0 && o.MaxRequestBodyBytes > 0,
                "Todos los límites de AbuseProtection deben ser positivos.").ValidateOnStart();
        builder.Services.AddSingleton<RequestAdmission>();
        builder.Services.AddRateLimiter(_ => { });
        builder.Services.AddOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>()
            .Configure<IOptions<AbuseProtectionOptions>>((options, settings) =>
            {
                var limits = settings.Value;
                options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                    PartitionedRateLimiter.Create<HttpContext, string>(context => Window(IdentityKey(context),
                        context.User.Identity?.IsAuthenticated == true ? limits.UserRequestsPerMinute : limits.AnonymousRequestsPerMinute)),
                    PartitionedRateLimiter.Create<HttpContext, string>(context => IsWrite(context)
                        ? Window(IdentityKey(context), limits.WritesPerMinute)
                        : RateLimitPartition.GetNoLimiter("read")));
                options.AddPolicy("accounts", context => Window(IpKey(context), limits.AccountRequestsPerMinute));
                // Email operations use IP even when a session exists: switching accounts must not reset this budget.
                options.AddPolicy("email", context => Window(IpKey(context), limits.EmailsPerMinute));
                options.AddPolicy("expensive", context => Window(IdentityKey(context), limits.ExpensiveRequestsPerMinute));
                options.OnRejected = (context, ct) => Reject(context.HttpContext, context.Lease, ct);
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            });

        // No forwarded header is trusted until the operator identifies the immediate proxy.
        var proxies = builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>() ?? [];
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = proxies.Length == 0 ? ForwardedHeaders.None :
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies) options.KnownProxies.Add(IPAddress.Parse(proxy));
        });
        builder.WebHost.ConfigureKestrel((context, options) =>
            options.Limits.MaxRequestBodySize = context.Configuration
                .GetValue<long?>("AbuseProtection:MaxRequestBodyBytes") ?? 1_048_576);
    }

    private static bool IsWrite(HttpContext context) =>
        !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) && !HttpMethods.IsOptions(context.Request.Method);
    private static string IpKey(HttpContext context) => "ip:" +
        (context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown");
    private static string IdentityKey(HttpContext context) => context.User.Identity?.IsAuthenticated == true &&
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } id ? "user:" + id : IpKey(context);
    private static RateLimitPartition<string> Window(string key, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

    internal static async ValueTask Reject(HttpContext context, RateLimitLease lease, CancellationToken ct)
    {
        var seconds = lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? Math.Max(1, Math.Ceiling(retry.TotalSeconds)) : 1;
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        context.Response.Headers.CacheControl = "no-store";
        await Results.Problem(statusCode: 429, title: "Demasiadas solicitudes. Esperá antes de intentar nuevamente.").ExecuteAsync(context);
    }
}

/// <summary>Bounds work before cookie validation (which queries the database). One budget per API process.</summary>
public sealed class RequestAdmission : IDisposable
{
    private readonly FixedWindowRateLimiter requests;
    private readonly ConcurrencyLimiter concurrent;
    private readonly long maxBody;
    public RequestAdmission(IOptions<AbuseProtectionOptions> options)
    {
        var limits = options.Value;
        maxBody = limits.MaxRequestBodyBytes;
        requests = new(new() { PermitLimit = limits.RequestsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
        concurrent = new(new() { PermitLimit = limits.ConcurrentRequests, QueueLimit = 0 });
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        using var rate = requests.AttemptAcquire();
        if (!rate.IsAcquired) { await AbuseProtection.Reject(context, rate, context.RequestAborted); return; }
        // Only this explicitly marked binary route admits 5 MiB; all other routes retain their configured limit.
        var bodyLimit = context.GetEndpoint()?.Metadata.GetMetadata<ReceiptUploadMetadata>() is not null ? ReceiptUpload.MaxBytes : maxBody;
        var bodyFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodyFeature is { IsReadOnly: false }) bodyFeature.MaxRequestBodySize = bodyLimit;
        if (context.Request.ContentLength > bodyLimit)
        {
            await Results.Problem(statusCode: 413, title: "La solicitud supera el tamaño permitido.").ExecuteAsync(context);
            return;
        }
        using var lease = concurrent.AttemptAcquire();
        if (!lease.IsAcquired) { await AbuseProtection.Reject(context, lease, context.RequestAborted); return; }
        await next(context);
    }

    public void Dispose() { requests.Dispose(); concurrent.Dispose(); }
}
