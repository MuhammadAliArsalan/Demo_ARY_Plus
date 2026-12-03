using AryPlus.Api.Options;
using AryPlus.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AryPlus.Api.Controllers;

/// <summary>
/// Image proxy for hosts that block hotlinking. images.aryplus.tv returns 403 whenever the Referer
/// is not aryplus.tv; this endpoint fetches without a Referer. Only image/* responses are passed on.
/// </summary>
[ApiController]
[Route("api/image")]
[EnableRateLimiting(RateLimitOptions.ProxyPolicyName)]
public sealed class ImageController : MediaProxyControllerBase
{
    private readonly ProxyFetcher _fetcher;
    private readonly ImageProxyOptions _options;
    private readonly ILogger<ImageController> _logger;

    public ImageController(ProxyFetcher fetcher, IOptions<ImageProxyOptions> options, ILogger<ImageController> logger)
    {
        _fetcher = fetcher;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Proxy an allowlisted image.</summary>
    /// <param name="url">Absolute URL on an allowlisted host.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Get([FromQuery] string? url, CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return Problem(title: "Image proxy disabled", detail: "ImageProxy:Enabled is false.", statusCode: StatusCodes.Status404NotFound);
        }

        bool isAllowed = ProxyUrlGuard.TryValidate(url, _options.AllowedHosts, out Uri? targetUrl, out string? rejectionReason);
        if (!isAllowed || targetUrl is null)
        {
            _logger.LogWarning("Image proxy rejected {Url}: {Reason}", url, rejectionReason);
            return Problem(title: "URL not allowed", detail: rejectionReason, statusCode: StatusCodes.Status400BadRequest);
        }

        using ProxyFetchResult fetchResult = await _fetcher.FetchAsync(targetUrl, _options.AllowedHosts, rangeHeader: null, cancellationToken);
        if (fetchResult.Response is null)
        {
            return FetchErrorProblem(fetchResult);
        }

        HttpResponseMessage upstream = fetchResult.Response;
        int upstreamStatus = (int)upstream.StatusCode;
        if (!upstream.IsSuccessStatusCode)
        {
            _logger.LogWarning("Image proxy upstream {Url} responded {StatusCode}", fetchResult.FinalUrl, upstreamStatus);
            return UpstreamStatusProblem(upstreamStatus);
        }

        string? mediaType = upstream.Content.Headers.ContentType?.MediaType;
        bool isImage = mediaType is not null && mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        if (!isImage)
        {
            _logger.LogWarning("Image proxy refused non-image content type {ContentType} from {Url}", mediaType, fetchResult.FinalUrl);
            return Problem(title: "Not an image", detail: "The URL did not return an image.", statusCode: StatusCodes.Status502BadGateway);
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        EmptyResult streamed = await StreamThroughAsync(upstream, "public, max-age=86400", cancellationToken);
        return streamed;
    }
}
