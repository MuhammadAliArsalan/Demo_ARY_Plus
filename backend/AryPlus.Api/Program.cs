using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AryPlus.Api.Clients;
using AryPlus.Api.Controllers;
using AryPlus.Api.Infrastructure;
using AryPlus.Api.Options;
using AryPlus.Api.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// ---------- Options (appsettings.json, overridable by env vars like AryApi__ApiKey) ----------
builder.Services.AddOptions<AryApiOptions>()
    .Bind(builder.Configuration.GetSection(AryApiOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<CorsSettings>()
    .Bind(builder.Configuration.GetSection(CorsSettings.SectionName))
    .Validate(settings => settings.AllowedOrigins.All(origin => Uri.TryCreate(origin, UriKind.Absolute, out _)),
        "Cors:AllowedOrigins must contain absolute origins such as http://localhost:5173.")
    .ValidateOnStart();

builder.Services.AddOptions<StreamProxyOptions>()
    .Bind(builder.Configuration.GetSection(StreamProxyOptions.SectionName))
    .Validate(proxy => !proxy.Enabled || proxy.AllowedHosts.Any(host => !string.IsNullOrWhiteSpace(host)),
        "StreamProxy:AllowedHosts must list at least one host when the proxy is enabled.")
    .ValidateOnStart();

builder.Services.AddOptions<ImageProxyOptions>()
    .Bind(builder.Configuration.GetSection(ImageProxyOptions.SectionName))
    .Validate(proxy => !proxy.Enabled || proxy.AllowedHosts.Any(host => !string.IsNullOrWhiteSpace(host)),
        "ImageProxy:AllowedHosts must list at least one host when the proxy is enabled.")
    .ValidateOnStart();

builder.Services.AddOptions<RateLimitOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<ReverseProxyOptions>()
    .Bind(builder.Configuration.GetSection(ReverseProxyOptions.SectionName));

// ---------- JSON: camelCase out, strict numbers so the OpenAPI schema stays clean ----------
static void ConfigureOutputJson(JsonSerializerOptions options)
{
    options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.NumberHandling = JsonNumberHandling.Strict;
    options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
}

builder.Services.AddControllers()
    .AddJsonOptions(options => ConfigureOutputJson(options.JsonSerializerOptions));
// The OpenAPI generator and SeriesService (ETag hashing) read these.
builder.Services.ConfigureHttpJsonOptions(options => ConfigureOutputJson(options.SerializerOptions));

// ---------- Upstream client with resilience ----------
// Read at registration time: AddStandardResilienceHandler's callback has no IServiceProvider.
// Range-checked by the AryApiOptions validation at startup.
int upstreamTimeoutSeconds = builder.Configuration.GetValue<int?>($"{AryApiOptions.SectionName}:TimeoutSeconds") ?? 10;

builder.Services.AddHttpClient<IAryApiClient, AryApiClient>((serviceProvider, httpClient) =>
    {
        AryApiOptions aryOptions = serviceProvider.GetRequiredService<IOptions<AryApiOptions>>().Value;
        string baseUrl = aryOptions.BaseUrl.EndsWith('/') ? aryOptions.BaseUrl : aryOptions.BaseUrl + "/";

        httpClient.BaseAddress = new Uri(baseUrl);
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("AryPlusProxy/1.0");
        httpClient.DefaultRequestHeaders.Add("x-api-key", aryOptions.ApiKey);
        // The resilience handler owns timeouts; disable HttpClient's own 100s default.
        httpClient.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddStandardResilienceHandler(resilience =>
    {
        TimeSpan attemptTimeout = TimeSpan.FromSeconds(Math.Clamp(upstreamTimeoutSeconds, 1, 120));

        resilience.AttemptTimeout.Timeout = attemptTimeout;
        resilience.TotalRequestTimeout.Timeout = attemptTimeout * 3;
        resilience.Retry.MaxRetryAttempts = 2;
        // Polly requires the breaker's sampling window to be at least twice the attempt timeout.
        TimeSpan minimumSampling = attemptTimeout * 2 + TimeSpan.FromSeconds(1);
        resilience.CircuitBreaker.SamplingDuration = minimumSampling > TimeSpan.FromSeconds(30) ? minimumSampling : TimeSpan.FromSeconds(30);
    });

// Media proxy client: no auto-redirect (ProxyFetcher re-validates each hop), no Referer (hotlink protection).
builder.Services.AddHttpClient(ProxyFetcher.HttpClientName, httpClient =>
    {
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("AryPlusProxy/1.0");
        // Applies until response headers arrive (we use ResponseHeadersRead), so long segment bodies are fine.
        httpClient.Timeout = TimeSpan.FromSeconds(20);
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.None,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    });

// ---------- App services ----------
builder.Services.AddMemoryCache(options => options.SizeLimit = 2_000);
builder.Services.AddSingleton<SeriesMapper>();
builder.Services.AddScoped<ISeriesService, SeriesService>();
builder.Services.AddScoped<IShowListService, ShowListService>();
builder.Services.AddSingleton<ProxyFetcher>();

// ---------- Errors ----------
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UpstreamExceptionHandler>();

// ---------- CORS ----------
string[] allowedOrigins = builder.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>()?.AllowedOrigins ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsSettings.PolicyName, policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .WithMethods("GET", "HEAD", "OPTIONS")
            .WithHeaders("Accept", "Content-Type", "If-None-Match", "Range")
            .WithExposedHeaders("ETag", "Content-Range", "Content-Length", SeriesController.LovSourceHeader);
    });
});

// ---------- Rate limiting for the proxies (per client IP) ----------
RateLimitOptions rateLimitSettings = builder.Configuration.GetSection(RateLimitOptions.SectionName).Get<RateLimitOptions>() ?? new RateLimitOptions();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitOptions.ProxyPolicyName, httpContext =>
    {
        string clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        RateLimitPartition<string> partition = RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = rateLimitSettings.PermitLimit,
            Window = TimeSpan.FromSeconds(rateLimitSettings.WindowSeconds),
            QueueLimit = 0,
        });
        return partition;
    });
});

// ---------- Health + OpenAPI ----------
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

WebApplication app = builder.Build();

// ---------- Startup diagnostics ----------
ILogger startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
AryApiOptions configuredAryOptions = app.Services.GetRequiredService<IOptions<AryApiOptions>>().Value;
if (string.IsNullOrWhiteSpace(configuredAryOptions.ImageBaseUrl))
{
    startupLogger.LogWarning("AryApi:ImageBaseUrl is empty. Relative series image paths cannot be made absolute, so images will be null.");
}
if (string.IsNullOrWhiteSpace(configuredAryOptions.GenreImageBaseUrl))
{
    startupLogger.LogWarning("AryApi:GenreImageBaseUrl is empty. Genre icons fall back to AryApi:ImageBaseUrl.");
}

// ---------- Pipeline ----------
ReverseProxyOptions reverseProxy = app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value;
if (reverseProxy.TrustForwardedHeaders)
{
    // Only enable behind a proxy you control (the compose nginx). Gives the rate limiter the real client IP.
    ForwardedHeadersOptions forwardedOptions = new()
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1,
    };
    forwardedOptions.KnownNetworks.Clear();
    forwardedOptions.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedOptions);
}

// Always the ProblemDetails handler (not the developer page) so stack traces never reach clients.
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseCors(CorsSettings.PolicyName);
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
