using System.Text.Json.Serialization;

namespace AryPlus.Api.Models;

/// <summary>
/// Raw shape of <c>GET https://be.aryplus.tv/api/v2/cdn/pg/:seriesId?page=&amp;limit=&amp;sort=</c>,
/// the endpoint the aryplus.tv web app uses for a series' episode list. Upstream ignores <c>limit</c> (always 10).
/// </summary>
public sealed record UpstreamEpisodePage
{
    [JsonPropertyName("episode")]
    public List<UpstreamEpisode>? Episodes { get; init; }

    [JsonPropertyName("currentPage")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? CurrentPage { get; init; }

    [JsonPropertyName("limit")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? Limit { get; init; }

    [JsonPropertyName("totalEpisodes")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? TotalEpisodes { get; init; }

    [JsonPropertyName("totalPages")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? TotalPages { get; init; }

    [JsonPropertyName("hasNextPage")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? HasNextPage { get; init; }

    [JsonPropertyName("hasPreviousPage")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? HasPreviousPage { get; init; }
}

public sealed record UpstreamEpisode
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Id { get; init; }

    [JsonPropertyName("seriesId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeriesId { get; init; }

    [JsonPropertyName("videoEpNumber")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? VideoEpNumber { get; init; }

    [JsonPropertyName("videoSource")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? VideoSource { get; init; }

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Title { get; init; }

    [JsonPropertyName("imagePath")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImagePath { get; init; }

    /// <summary>Length in seconds, sent as a string (e.g. "2413").</summary>
    [JsonPropertyName("videoLength")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? VideoLength { get; init; }

    [JsonPropertyName("videoType")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? VideoType { get; init; }

    [JsonPropertyName("drmEnabled")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? DrmEnabled { get; init; }

    [JsonPropertyName("spriteUrl")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SpriteUrl { get; init; }

    [JsonPropertyName("tag")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Tag { get; init; }

    [JsonPropertyName("nextEpId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? NextEpId { get; init; }
}
