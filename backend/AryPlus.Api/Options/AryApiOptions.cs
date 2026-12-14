using System.ComponentModel.DataAnnotations;

namespace AryPlus.Api.Options;

/// <summary>Settings for the upstream ARY Plus API. Bound from the "AryApi" section.</summary>
public sealed class AryApiOptions
{
    public const string SectionName = "AryApi";

    [Required, Url]
    public string BaseUrl { get; set; } = "https://be.aryplus.tv";

    /// <summary>
    /// Value sent as the <c>x-api-key</c> header. Upstream answers 401 without it.
    /// This is the public web-client key embedded in the aryplus.tv JS bundle.
    /// </summary>
    [Required(AllowEmptyStrings = false, ErrorMessage = "AryApi:ApiKey is required (upstream returns 401 without it). Set it via appsettings or the AryApi__ApiKey environment variable.")]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Prefix for relative series image paths. Empty means "unknown": images will be null and a warning is logged.</summary>
    public string ImageBaseUrl { get; set; } = string.Empty;

    /// <summary>Prefix for relative genre icon paths. Falls back to <see cref="ImageBaseUrl"/> when empty.</summary>
    public string GenreImageBaseUrl { get; set; } = string.Empty;

    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 10;

    [Range(0, 1440)]
    public int CacheMinutes { get; set; } = 5;

    /// <summary>
    /// Cache lifetime of <c>/api/series/lov</c> when the upstream rail answered. A list built only from
    /// <see cref="FallbackShows"/> (upstream failed) is cached for <see cref="CacheMinutes"/> instead, so it recovers sooner.
    /// </summary>
    [Range(0, 1440)]
    public int LovCacheMinutes { get; set; } = 45;

    /// <summary>Relative path of the home rails endpoint. Point it somewhere invalid to exercise the fallback list.</summary>
    [Required(AllowEmptyStrings = false)]
    public string LovHomePath { get; set; } = "api/v2/homev2/v2/669f5e353fe1bf91a6a4e273/PK";

    /// <summary>Name of the home rail the show list is read from (case-insensitive).</summary>
    [Required(AllowEmptyStrings = false)]
    public string LovRailName { get; set; } = "DRAMAS";

    /// <summary>
    /// Shows merged into the list. Each ID is checked against <c>/api/series/{id}</c>: 404 or unpublished IDs are dropped
    /// with a warning, and the upstream title replaces <see cref="FallbackShow.Label"/>.
    /// </summary>
    public List<FallbackShow> FallbackShows { get; set; } = [];
}

public sealed class FallbackShow
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Used only when the upstream title cannot be fetched.</summary>
    public string Label { get; set; } = string.Empty;
}
