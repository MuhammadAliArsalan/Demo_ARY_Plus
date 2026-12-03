using System.Diagnostics;
using System.Net;

namespace AryPlus.Api.Services;

/// <summary>Outcome of a proxied fetch. Exactly one of Response / Error is set.</summary>
public sealed class ProxyFetchResult : IDisposable
{
    public HttpResponseMessage? Response { get; init; }

    /// <summary>The URL that was finally fetched (after allowed redirects).</summary>
    public Uri? FinalUrl { get; init; }

    public int? ErrorStatusCode { get; init; }
    public string? ErrorMessage { get; init; }

    public void Dispose() => Response?.Dispose();
}

/// <summary>
/// Fetches allowlisted URLs for the stream/image proxies. The underlying HttpClient has auto-redirect
/// disabled; redirects are followed here and every hop is re-validated against the allowlist, so an
/// allowed host can't bounce us to an internal address.
/// </summary>
public sealed class ProxyFetcher
{
    public const string HttpClientName = "MediaProxy";
    private const int MaxRedirects = 3;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ProxyFetcher> _logger;

    public ProxyFetcher(IHttpClientFactory httpClientFactory, ILogger<ProxyFetcher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ProxyFetchResult> FetchAsync(
        Uri initialUrl,
        IReadOnlyCollection<string> allowedHosts,
        string? rangeHeader,
        CancellationToken cancellationToken)
    {
        HttpClient httpClient = _httpClientFactory.CreateClient(HttpClientName);
        Uri currentUrl = initialUrl;

        for (int hop = 0; hop <= MaxRedirects; hop++)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, currentUrl);
            if (!string.IsNullOrWhiteSpace(rangeHeader))
            {
                request.Headers.TryAddWithoutValidation("Range", rangeHeader);
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            HttpResponseMessage response;
            try
            {
                response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (TaskCanceledException exception)
            {
                _logger.LogWarning(exception, "Proxy GET {Url} timed out", currentUrl);
                return new ProxyFetchResult { ErrorStatusCode = StatusCodes.Status504GatewayTimeout, ErrorMessage = "The media host did not respond in time." };
            }
            catch (HttpRequestException exception)
            {
                _logger.LogWarning(exception, "Proxy GET {Url} failed", currentUrl);
                return new ProxyFetchResult { ErrorStatusCode = StatusCodes.Status502BadGateway, ErrorMessage = "Could not reach the media host." };
            }

            int statusCode = (int)response.StatusCode;
            long elapsedMs = stopwatch.ElapsedMilliseconds;
            _logger.LogDebug("Proxy GET {Url} responded {StatusCode} in {ElapsedMs} ms", currentUrl, statusCode, elapsedMs);

            bool isRedirect = statusCode is >= 300 and < 400 && response.Headers.Location is not null;
            if (!isRedirect)
            {
                return new ProxyFetchResult { Response = response, FinalUrl = currentUrl };
            }

            Uri location = response.Headers.Location!;
            string locationText = location.OriginalString;
            // "/path" parses as an absolute file:// URI on Linux, so resolve root-relative values explicitly.
            bool isRelative = !location.IsAbsoluteUri || locationText.StartsWith('/');
            Uri nextUrl = isRelative ? new Uri(currentUrl, locationText) : location;
            response.Dispose();

            bool redirectAllowed = ProxyUrlGuard.TryValidate(nextUrl.AbsoluteUri, allowedHosts, out Uri? validatedNext, out string? reason);
            if (!redirectAllowed || validatedNext is null)
            {
                _logger.LogWarning("Proxy refused redirect from {Url} to {Location}: {Reason}", currentUrl, nextUrl, reason);
                return new ProxyFetchResult { ErrorStatusCode = StatusCodes.Status502BadGateway, ErrorMessage = "The media host redirected to a host that is not allowed." };
            }

            currentUrl = validatedNext;
        }

        return new ProxyFetchResult { ErrorStatusCode = (int)HttpStatusCode.BadGateway, ErrorMessage = "Too many redirects." };
    }
}
