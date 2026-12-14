using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using AryPlus.Api.Clients;
using AryPlus.Api.Models;
using AryPlus.Api.Options;
using AryPlus.Api.ViewModel;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AryPlus.Api.Services;

/// <summary>The show list plus where it came from: <see cref="ShowListService.SourceUpstream"/> or <see cref="ShowListService.SourceFallback"/>.</summary>
public sealed record ShowListResult(IReadOnlyList<ShowListItemDto> Items, string Source);

public interface IShowListService
{
    Task<ShowListResult> GetShowListAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Builds the show picker list: the upstream home rail named <see cref="AryApiOptions.LovRailName"/>, merged with the
/// verified <see cref="AryApiOptions.FallbackShows"/>. Deduplicated by ID (upstream wins), sorted by name, cached.
/// </summary>
public sealed partial class ShowListService : IShowListService
{
    public const string SourceUpstream = "upstream";
    public const string SourceFallback = "fallback";

    private const string CacheKey = "lov:shows";
    private const int FallbackCheckConcurrency = 4;

    // One rebuild at a time, so a cold cache doesn't send a burst of identical upstream calls.
    private static readonly SemaphoreSlim BuildGate = new(1, 1);

    private static readonly StringComparer NameComparer = StringComparer.InvariantCultureIgnoreCase;

    [GeneratedRegex("^[0-9a-f]{24}$")]
    private static partial Regex ObjectIdRegex();

    private readonly IAryApiClient _client;
    private readonly IMemoryCache _cache;
    private readonly AryApiOptions _options;
    private readonly ILogger<ShowListService> _logger;

    public ShowListService(IAryApiClient client, IMemoryCache cache, IOptions<AryApiOptions> options, ILogger<ShowListService> logger)
    {
        _client = client;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ShowListResult> GetShowListAsync(CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(CacheKey, out ShowListResult? cached) && cached is not null)
        {
            return cached;
        }

        await BuildGate.WaitAsync(cancellationToken);
        try
        {
            // Another request may have filled the cache while we waited.
            if (_cache.TryGetValue(CacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            ShowListResult result = await BuildAsync(cancellationToken);
            StoreInCache(result);
            return result;
        }
        finally
        {
            BuildGate.Release();
        }
    }

    private async Task<ShowListResult> BuildAsync(CancellationToken cancellationToken)
    {
        Dictionary<string, ShowListItemDto> shows = new(StringComparer.Ordinal);
        ExceptionDispatchInfo? upstreamFailure = null;
        bool upstreamUnreachable = false;

        try
        {
            UpstreamHomeResponse home = await _client.GetHomeAsync(_options.LovHomePath, cancellationToken);
            foreach (ShowListItemDto show in ReadRail(home))
            {
                shows.TryAdd(show.Id, show);
            }

            if (shows.Count == 0)
            {
                _logger.LogWarning("Home rail '{RailName}' is missing or has no usable shows; using the fallback list", _options.LovRailName);
            }
        }
        catch (UpstreamException exception)
        {
            // Timeouts, HTTP errors and malformed JSON all land here; the client already logged the details.
            upstreamFailure = ExceptionDispatchInfo.Capture(exception);
            // No status code means no response at all (timeout, network, open circuit): checking fallback IDs would fail the same way.
            upstreamUnreachable = exception.UpstreamStatusCode is null;
            _logger.LogWarning("Show list upstream request failed ({Message}, upstream status {UpstreamStatus}); using the fallback list",
                exception.Message, exception.UpstreamStatusCode);
        }

        string source = shows.Count > 0 ? SourceUpstream : SourceFallback;

        List<FallbackShow> missingFallbacks = GetFallbackCandidates(shows);
        if (upstreamUnreachable)
        {
            _logger.LogWarning("Upstream is unreachable; adding {Count} fallback shows with their configured labels, unverified", missingFallbacks.Count);
            foreach (FallbackShow fallback in missingFallbacks)
            {
                AddFallbackWithLabel(shows, fallback);
            }
        }
        else
        {
            IReadOnlyList<ShowListItemDto> verified = await VerifyFallbacksAsync(missingFallbacks, cancellationToken);
            foreach (ShowListItemDto show in verified)
            {
                shows.TryAdd(show.Id, show);
            }
        }

        if (shows.Count == 0 && upstreamFailure is not null)
        {
            // Nothing to show at all: surface the upstream error as ProblemDetails (502/504).
            upstreamFailure.Throw();
        }

        List<ShowListItemDto> sorted = shows.Values
            .OrderBy(show => show.Name, NameComparer)
            .ThenBy(show => show.Id, StringComparer.Ordinal)
            .ToList();

        _logger.LogInformation("Built show list: {Count} shows, source {Source}", sorted.Count, source);
        return new ShowListResult(sorted, source);
    }

    /// <summary>Shows from the configured rail. Items without a valid ID or title, or explicitly unpublished, are skipped.</summary>
    private IEnumerable<ShowListItemDto> ReadRail(UpstreamHomeResponse home)
    {
        List<UpstreamHomeRail> rails = home.Home?.HomeData ?? [];
        string railName = _options.LovRailName.Trim();
        UpstreamHomeRail? rail = rails.FirstOrDefault(candidate => NameComparer.Equals(candidate.Name?.Trim(), railName));

        if (rail is null
            || rail.Data.ValueKind != JsonValueKind.Object
            || !rail.Data.TryGetProperty("series", out JsonElement seriesArray)
            || seriesArray.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (JsonElement element in seriesArray.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            UpstreamHomeSeries? series;
            try
            {
                series = element.Deserialize<UpstreamHomeSeries>();
            }
            catch (JsonException)
            {
                continue;
            }

            string? id = NormalizeId(series?.Id);
            string? name = ValueNormalizer.Clean(series?.Title);
            if (id is null || name is null || !IsPublishedOrUnknown(series?.Status))
            {
                continue;
            }

            yield return new ShowListItemDto { Id = id, Name = name };
        }
    }

    /// <summary>Configured fallback shows with a valid ID that the upstream rail did not already provide.</summary>
    private List<FallbackShow> GetFallbackCandidates(Dictionary<string, ShowListItemDto> existing)
    {
        List<FallbackShow> candidates = [];
        HashSet<string> seen = new(existing.Keys, StringComparer.Ordinal);

        foreach (FallbackShow fallback in _options.FallbackShows)
        {
            string? id = NormalizeId(fallback.Id);
            if (id is null)
            {
                _logger.LogWarning("Fallback show '{Id}' ({Label}) is not a valid series ID; skipped", fallback.Id, fallback.Label);
                continue;
            }

            if (seen.Add(id))
            {
                candidates.Add(new FallbackShow { Id = id, Label = fallback.Label });
            }
        }

        return candidates;
    }

    /// <summary>
    /// Checks each fallback ID against <c>/api/series/{id}</c>. 404 or unpublished: dropped with a warning.
    /// Other upstream errors: kept with the configured label, since the ID cannot be disproved.
    /// </summary>
    private async Task<IReadOnlyList<ShowListItemDto>> VerifyFallbacksAsync(List<FallbackShow> fallbacks, CancellationToken cancellationToken)
    {
        ConcurrentBag<ShowListItemDto> verified = [];
        ParallelOptions parallelOptions = new()
        {
            MaxDegreeOfParallelism = FallbackCheckConcurrency,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(fallbacks, parallelOptions, async (fallback, token) =>
        {
            try
            {
                UpstreamSeries series = await _client.GetSeriesAsync(fallback.Id, token);
                if (!IsPublishedOrUnknown(series.Status))
                {
                    _logger.LogWarning("Fallback show {Id} ({Label}) is not published (status '{Status}'); dropped", fallback.Id, fallback.Label, series.Status);
                    return;
                }

                string? name = ValueNormalizer.Clean(series.Title) ?? ValueNormalizer.Clean(fallback.Label);
                if (name is null)
                {
                    _logger.LogWarning("Fallback show {Id} has no title upstream and no label; dropped", fallback.Id);
                    return;
                }

                verified.Add(new ShowListItemDto { Id = fallback.Id, Name = name });
            }
            catch (UpstreamNotFoundException)
            {
                _logger.LogWarning("Fallback show {Id} ({Label}) was not found upstream (404); dropped", fallback.Id, fallback.Label);
            }
            catch (UpstreamException exception)
            {
                _logger.LogWarning("Could not verify fallback show {Id} ({Label}): {Message}; keeping its configured label",
                    fallback.Id, fallback.Label, exception.Message);
                string? label = ValueNormalizer.Clean(fallback.Label);
                if (label is not null)
                {
                    verified.Add(new ShowListItemDto { Id = fallback.Id, Name = label });
                }
            }
        });

        return verified.ToList();
    }

    private void AddFallbackWithLabel(Dictionary<string, ShowListItemDto> shows, FallbackShow fallback)
    {
        string? label = ValueNormalizer.Clean(fallback.Label);
        if (label is null)
        {
            _logger.LogWarning("Fallback show {Id} has no label; skipped", fallback.Id);
            return;
        }

        shows.TryAdd(fallback.Id, new ShowListItemDto { Id = fallback.Id, Name = label });
    }

    private void StoreInCache(ShowListResult result)
    {
        // A fallback-only list is kept for the short series lifetime so the upstream list comes back soon after recovery.
        int minutes = result.Source == SourceUpstream ? _options.LovCacheMinutes : _options.CacheMinutes;
        if (minutes <= 0)
        {
            return;
        }

        MemoryCacheEntryOptions entryOptions = new()
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(minutes),
            Size = 1,
        };
        _cache.Set(CacheKey, result, entryOptions);
    }

    private static string? NormalizeId(string? id)
    {
        string? cleaned = ValueNormalizer.Clean(id)?.ToLowerInvariant();
        bool isValid = cleaned is not null && ObjectIdRegex().IsMatch(cleaned);
        return isValid ? cleaned : null;
    }

    private static bool IsPublishedOrUnknown(string? status)
    {
        string? cleaned = ValueNormalizer.Clean(status);
        bool publishedOrUnknown = cleaned is null || string.Equals(cleaned, "published", StringComparison.OrdinalIgnoreCase);
        return publishedOrUnknown;
    }
}
