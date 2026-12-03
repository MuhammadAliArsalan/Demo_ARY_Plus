using System.Security.Cryptography;
using System.Text.Json;
using AryPlus.Api.Clients;
using AryPlus.Api.Models;
using AryPlus.Api.Options;
using AryPlus.Api.ViewModel;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AryPlus.Api.Services;

/// <summary>A value plus a strong ETag computed from its serialized JSON.</summary>
public sealed record CachedResult<T>(T Value, string ETag);

public interface ISeriesService
{
    Task<CachedResult<SeriesDto>> GetSeriesAsync(string id, CancellationToken cancellationToken);

    Task<CachedResult<EpisodePageDto>> GetEpisodesAsync(string seriesId, int page, string sort, CancellationToken cancellationToken);
}

/// <summary>Fetches from upstream, maps to view models, and caches the result in <see cref="IMemoryCache"/>.</summary>
public sealed class SeriesService : ISeriesService
{
    private readonly IAryApiClient _client;
    private readonly SeriesMapper _mapper;
    private readonly IMemoryCache _cache;
    private readonly AryApiOptions _options;
    private readonly JsonSerializerOptions _outputJsonOptions;
    private readonly ILogger<SeriesService> _logger;

    public SeriesService(
        IAryApiClient client,
        SeriesMapper mapper,
        IMemoryCache cache,
        IOptions<AryApiOptions> options,
        IOptions<JsonOptions> jsonOptions,
        ILogger<SeriesService> logger)
    {
        _client = client;
        _mapper = mapper;
        _cache = cache;
        _options = options.Value;
        _outputJsonOptions = jsonOptions.Value.SerializerOptions;
        _logger = logger;
    }

    public async Task<CachedResult<SeriesDto>> GetSeriesAsync(string id, CancellationToken cancellationToken)
    {
        string cacheKey = $"series:{id}";
        if (_cache.TryGetValue(cacheKey, out CachedResult<SeriesDto>? cached) && cached is not null)
        {
            _logger.LogDebug("Cache hit for {CacheKey}", cacheKey);
            return cached;
        }

        UpstreamSeries upstream = await _client.GetSeriesAsync(id, cancellationToken);
        SeriesDto dto = _mapper.MapSeries(upstream, id);
        CachedResult<SeriesDto> result = CreateResult(dto);

        StoreInCache(cacheKey, result);
        return result;
    }

    public async Task<CachedResult<EpisodePageDto>> GetEpisodesAsync(string seriesId, int page, string sort, CancellationToken cancellationToken)
    {
        string cacheKey = $"episodes:{seriesId}:{page}:{sort}";
        if (_cache.TryGetValue(cacheKey, out CachedResult<EpisodePageDto>? cached) && cached is not null)
        {
            _logger.LogDebug("Cache hit for {CacheKey}", cacheKey);
            return cached;
        }

        UpstreamEpisodePage upstream = await _client.GetEpisodesAsync(seriesId, page, sort, cancellationToken);
        EpisodePageDto dto = _mapper.MapEpisodePage(upstream, page, sort);
        CachedResult<EpisodePageDto> result = CreateResult(dto);

        StoreInCache(cacheKey, result);
        return result;
    }

    private CachedResult<T> CreateResult<T>(T value)
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(value, _outputJsonOptions);
        byte[] hash = SHA256.HashData(json);
        string hashText = Convert.ToHexString(hash, 0, 16).ToLowerInvariant();
        string etag = $"\"{hashText}\"";
        return new CachedResult<T>(value, etag);
    }

    private void StoreInCache<T>(string cacheKey, CachedResult<T> result)
    {
        if (_options.CacheMinutes <= 0)
        {
            return;
        }

        TimeSpan lifetime = TimeSpan.FromMinutes(_options.CacheMinutes);
        MemoryCacheEntryOptions entryOptions = new()
        {
            AbsoluteExpirationRelativeToNow = lifetime,
            Size = 1,
        };
        _cache.Set(cacheKey, result, entryOptions);
    }
}
