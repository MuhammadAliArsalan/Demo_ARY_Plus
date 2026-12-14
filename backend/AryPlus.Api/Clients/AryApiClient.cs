using System.Diagnostics;
using System.Net;
using System.Text.Json;
using AryPlus.Api.Models;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace AryPlus.Api.Clients;

/// <summary>
/// Typed <see cref="HttpClient"/> wrapper. BaseAddress, the x-api-key header and the resilience
/// pipeline (retry, timeouts, circuit breaker) are configured in Program.cs via AddHttpClient.
/// </summary>
public sealed class AryApiClient : IAryApiClient
{
    // Upstream always returns 10 episodes per page regardless of the limit parameter.
    public const int EpisodePageSize = 10;

    private static readonly JsonSerializerOptions UpstreamJsonOptions = new(JsonSerializerDefaults.General);

    private readonly HttpClient _httpClient;
    private readonly ILogger<AryApiClient> _logger;

    public AryApiClient(HttpClient httpClient, ILogger<AryApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<UpstreamSeries> GetSeriesAsync(string id, CancellationToken cancellationToken)
    {
        string escapedId = Uri.EscapeDataString(id);
        string relativeUrl = $"api/series/{escapedId}";

        UpstreamSeries series = await GetJsonAsync<UpstreamSeries>(relativeUrl, $"Series '{id}' was not found upstream.", cancellationToken);
        return series;
    }

    public async Task<UpstreamEpisodePage> GetEpisodesAsync(string seriesId, int page, string sort, CancellationToken cancellationToken)
    {
        string escapedId = Uri.EscapeDataString(seriesId);
        string escapedSort = Uri.EscapeDataString(sort);
        string relativeUrl = $"api/v2/cdn/pg/{escapedId}?page={page}&limit={EpisodePageSize}&sort={escapedSort}";

        UpstreamEpisodePage episodePage = await GetJsonAsync<UpstreamEpisodePage>(relativeUrl, $"Episodes for series '{seriesId}' were not found upstream.", cancellationToken);
        return episodePage;
    }

    public async Task<UpstreamHomeResponse> GetHomeAsync(string relativePath, CancellationToken cancellationToken)
    {
        string relativeUrl = relativePath.TrimStart('/');

        UpstreamHomeResponse home = await GetJsonAsync<UpstreamHomeResponse>(relativeUrl, "The home rails were not found upstream.", cancellationToken);
        return home;
    }

    private async Task<T> GetJsonAsync<T>(string relativeUrl, string notFoundMessage, CancellationToken cancellationToken)
        where T : class
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        HttpResponseMessage response;

        try
        {
            response = await _httpClient.GetAsync(relativeUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller (browser) went away. Not an upstream failure; let it propagate.
            throw;
        }
        catch (Exception exception) when (exception is TimeoutRejectedException or TaskCanceledException or OperationCanceledException)
        {
            long elapsedMs = stopwatch.ElapsedMilliseconds;
            _logger.LogWarning(exception, "Upstream GET {Url} timed out after {ElapsedMs} ms", relativeUrl, elapsedMs);
            throw new UpstreamTimeoutException("The ARY Plus API did not respond in time.", exception);
        }
        catch (BrokenCircuitException exception)
        {
            _logger.LogWarning(exception, "Upstream GET {Url} rejected: circuit breaker is open", relativeUrl);
            throw new UpstreamException("The ARY Plus API is temporarily unavailable.", null, exception);
        }
        catch (HttpRequestException exception)
        {
            long elapsedMs = stopwatch.ElapsedMilliseconds;
            _logger.LogWarning(exception, "Upstream GET {Url} failed after {ElapsedMs} ms", relativeUrl, elapsedMs);
            throw new UpstreamException("Could not reach the ARY Plus API.", null, exception);
        }

        using (response)
        {
            int statusCode = (int)response.StatusCode;
            long elapsedMs = stopwatch.ElapsedMilliseconds;
            _logger.LogInformation("Upstream GET {Url} responded {StatusCode} in {ElapsedMs} ms", relativeUrl, statusCode, elapsedMs);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new UpstreamNotFoundException(notFoundMessage);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UpstreamException($"The ARY Plus API returned an error ({statusCode}).", statusCode);
            }

            T? payload;
            try
            {
                await using Stream contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
                payload = await JsonSerializer.DeserializeAsync<T>(contentStream, UpstreamJsonOptions, cancellationToken);
            }
            catch (JsonException exception)
            {
                _logger.LogWarning(exception, "Upstream GET {Url} returned JSON we could not parse", relativeUrl);
                throw new UpstreamException("The ARY Plus API returned an unexpected response.", statusCode, exception);
            }

            if (payload is null)
            {
                throw new UpstreamException("The ARY Plus API returned an empty response.", statusCode);
            }

            return payload;
        }
    }
}
