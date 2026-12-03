using System.Text;
using AryPlus.Api.Options;
using AryPlus.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AryPlus.Api.Controllers;

/// <summary>
/// Optional HLS proxy, used by the frontend only when direct playback fails (e.g. CORS).
/// Playlists are rewritten so every nested URI also goes through this endpoint; segments are streamed.
/// </summary>
[ApiController]
[Route("api/stream")]
[EnableRateLimiting(RateLimitOptions.ProxyPolicyName)]
public sealed class StreamController : MediaProxyControllerBase
{
    private const int MaxPlaylistBytes = 5 * 1024 * 1024;
    private const string PlaylistContentType = "application/vnd.apple.mpegurl";

    private readonly ProxyFetcher _fetcher;
    private readonly StreamProxyOptions _options;
    private readonly ILogger<StreamController> _logger;

    public StreamController(ProxyFetcher fetcher, IOptions<StreamProxyOptions> options, ILogger<StreamController> logger)
    {
        _fetcher = fetcher;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Proxy an allowlisted HLS playlist (.m3u8) or segment (.ts / .m4s / key).</summary>
    /// <param name="url">Absolute URL on an allowlisted host.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Get([FromQuery] string? url, CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return Problem(title: "Stream proxy disabled", detail: "StreamProxy:Enabled is false.", statusCode: StatusCodes.Status404NotFound);
        }

        bool isAllowed = ProxyUrlGuard.TryValidate(url, _options.AllowedHosts, out Uri? targetUrl, out string? rejectionReason);
        if (!isAllowed || targetUrl is null)
        {
            _logger.LogWarning("Stream proxy rejected {Url}: {Reason}", url, rejectionReason);
            return Problem(title: "URL not allowed", detail: rejectionReason, statusCode: StatusCodes.Status400BadRequest);
        }

        string? rangeHeader = Request.Headers.Range.ToString();
        using ProxyFetchResult fetchResult = await _fetcher.FetchAsync(targetUrl, _options.AllowedHosts, rangeHeader, cancellationToken);

        if (fetchResult.Response is null || fetchResult.FinalUrl is null)
        {
            return FetchErrorProblem(fetchResult);
        }

        HttpResponseMessage upstream = fetchResult.Response;
        int upstreamStatus = (int)upstream.StatusCode;
        if (!upstream.IsSuccessStatusCode)
        {
            _logger.LogWarning("Stream proxy upstream {Url} responded {StatusCode}", fetchResult.FinalUrl, upstreamStatus);
            return UpstreamStatusProblem(upstreamStatus);
        }

        string? upstreamContentType = upstream.Content.Headers.ContentType?.MediaType;
        bool isPlaylist = HlsPlaylistRewriter.LooksLikePlaylist(fetchResult.FinalUrl, upstreamContentType);

        if (!isPlaylist)
        {
            // Segment / key: stream through, never buffered. Segments are immutable, so cache them hard.
            EmptyResult streamed = await StreamThroughAsync(upstream, "public, max-age=86400", cancellationToken);
            return streamed;
        }

        long? declaredLength = upstream.Content.Headers.ContentLength;
        if (declaredLength > MaxPlaylistBytes)
        {
            return Problem(title: "Playlist too large", detail: "The playlist exceeds the proxy size limit.", statusCode: StatusCodes.Status502BadGateway);
        }

        string playlistText = await ReadLimitedStringAsync(upstream, cancellationToken);
        string proxyPath = $"{Request.PathBase}/api/stream";
        string rewritten = HlsPlaylistRewriter.Rewrite(playlistText, fetchResult.FinalUrl, proxyPath);

        Response.Headers.CacheControl = "public, max-age=30";
        ContentResult content = Content(rewritten, PlaylistContentType, Encoding.UTF8);
        return content;
    }

    private static async Task<string> ReadLimitedStringAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using Stream body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using MemoryStream buffer = new();

        byte[] chunk = new byte[16 * 1024];
        int read;
        while ((read = await body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxPlaylistBytes)
            {
                throw new InvalidOperationException("Playlist exceeded the proxy size limit.");
            }
            buffer.Write(chunk, 0, read);
        }

        string text = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        return text;
    }
}
