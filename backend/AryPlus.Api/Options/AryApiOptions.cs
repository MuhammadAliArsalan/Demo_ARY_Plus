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
}
