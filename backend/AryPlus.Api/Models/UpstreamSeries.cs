using System.Text.Json;
using System.Text.Json.Serialization;

namespace AryPlus.Api.Models;

/// <summary>
/// Raw shape of <c>GET https://be.aryplus.tv/api/series/:id</c>.
/// Property names are kept exactly as upstream sends them, including the misspelled <c>seiresCDN*</c> keys.
/// Only fields we use are mapped; everything else is ignored.
/// </summary>
public sealed record UpstreamSeries
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Title { get; init; }

    [JsonPropertyName("description")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Description { get; init; }

    [JsonPropertyName("cast")]
    public JsonElement Cast { get; init; }

    [JsonPropertyName("seriesYT")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeriesYT { get; init; }

    // Misspelled upstream keys, kept verbatim.
    [JsonPropertyName("seiresCDN")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeiresCDN { get; init; }

    [JsonPropertyName("seiresCDNWebLink")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeiresCDNWebLink { get; init; }

    [JsonPropertyName("seiresCDNWebKey")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeiresCDNWebKey { get; init; }

    [JsonPropertyName("imagePoster")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImagePoster { get; init; }

    [JsonPropertyName("imageCoverMobile")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImageCoverMobile { get; init; }

    [JsonPropertyName("imageCoverDesktop")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImageCoverDesktop { get; init; }

    [JsonPropertyName("imageCoverBig")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImageCoverBig { get; init; }

    [JsonPropertyName("imageCoverExtra")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ImageCoverExtra { get; init; }

    [JsonPropertyName("logo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Logo { get; init; }

    [JsonPropertyName("trailer")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Trailer { get; init; }

    [JsonPropertyName("ost")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Ost { get; init; }

    [JsonPropertyName("day")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Day { get; init; }

    [JsonPropertyName("time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Time { get; init; }

    /// <summary>
    /// Usually an array of genre objects, but the aryplus.tv client also handles an array of strings
    /// or a comma-separated string, so it is kept as raw JSON and interpreted in the mapper.
    /// </summary>
    [JsonPropertyName("genreId")]
    public JsonElement GenreId { get; init; }

    [JsonPropertyName("status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Status { get; init; }

    [JsonPropertyName("adsManager")]
    public UpstreamAdsManager? AdsManager { get; init; }

    [JsonPropertyName("seriesType")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeriesType { get; init; }

    [JsonPropertyName("seriesLayout")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SeriesLayout { get; init; }

    [JsonPropertyName("isLive")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? IsLive { get; init; }

    [JsonPropertyName("releaseDate")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? ReleaseDate { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Duration { get; init; }

    [JsonPropertyName("drmEnabled")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? DrmEnabled { get; init; }

    [JsonPropertyName("episodeSortOrder")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? EpisodeSortOrder { get; init; }

    [JsonPropertyName("spriteUrl")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? SpriteUrl { get; init; }

    [JsonPropertyName("episodeCount")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int? EpisodeCount { get; init; }
}

public sealed record UpstreamAdsManager
{
    [JsonPropertyName("tag")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Tag { get; init; }
}

/// <summary>One element of the upstream <c>genreId</c> array.</summary>
public sealed record UpstreamGenre
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Title { get; init; }

    [JsonPropertyName("description")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Description { get; init; }

    [JsonPropertyName("image")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Image { get; init; }

    [JsonPropertyName("published")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool? Published { get; init; }
}
