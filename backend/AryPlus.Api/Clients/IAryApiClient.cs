using AryPlus.Api.Models;

namespace AryPlus.Api.Clients;

/// <summary>Typed client for https://be.aryplus.tv. Throws <see cref="UpstreamException"/> subtypes on failure.</summary>
public interface IAryApiClient
{
    /// <summary>GET /api/series/{id}</summary>
    Task<UpstreamSeries> GetSeriesAsync(string id, CancellationToken cancellationToken);

    /// <summary>GET /api/v2/cdn/pg/{seriesId}?page=&amp;limit=10&amp;sort=</summary>
    Task<UpstreamEpisodePage> GetEpisodesAsync(string seriesId, int page, string sort, CancellationToken cancellationToken);

    /// <summary>GET {relativePath}, the home rails endpoint (AryApi:LovHomePath).</summary>
    Task<UpstreamHomeResponse> GetHomeAsync(string relativePath, CancellationToken cancellationToken);
}
