using AryPlus.Api.Clients;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace AryPlus.Api.Infrastructure;

/// <summary>
/// Converts exceptions to ProblemDetails. Upstream 404 -> 404, timeout -> 504, other upstream failures -> 502,
/// anything else -> 500. Only our own safe messages reach the client; stack traces and upstream bodies are logged only.
/// </summary>
public sealed class UpstreamExceptionHandler : IExceptionHandler
{
    private const int ClientClosedRequest = 499;

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<UpstreamExceptionHandler> _logger;

    public UpstreamExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<UpstreamExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogDebug("Request {Path} was cancelled by the client", httpContext.Request.Path);
            httpContext.Response.StatusCode = ClientClosedRequest;
            return true;
        }

        (int statusCode, string title, string detail) = exception switch
        {
            UpstreamNotFoundException notFound => (StatusCodes.Status404NotFound, "Not found", notFound.Message),
            UpstreamTimeoutException timeout => (StatusCodes.Status504GatewayTimeout, "Upstream timeout", timeout.Message),
            UpstreamException upstream => (StatusCodes.Status502BadGateway, "Upstream error", upstream.Message),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error", "An unexpected error occurred."),
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            int? upstreamStatus = (exception as UpstreamException)?.UpstreamStatusCode;
            _logger.LogWarning("Upstream failure for {Path}: {StatusCode} (upstream status {UpstreamStatus}) {Detail}",
                httpContext.Request.Path, statusCode, upstreamStatus, detail);
        }

        if (httpContext.Response.HasStarted)
        {
            // Body already streaming (e.g. a proxied segment); nothing safe left to write.
            return true;
        }

        httpContext.Response.StatusCode = statusCode;
        ProblemDetails problem = new()
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
        };

        ProblemDetailsContext context = new()
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        };
        bool written = await _problemDetailsService.TryWriteAsync(context);
        return written;
    }
}
