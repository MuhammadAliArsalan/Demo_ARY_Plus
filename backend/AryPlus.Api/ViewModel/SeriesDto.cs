using System.Text.Json.Serialization;

namespace AryPlus.Api.ViewModel;

/// <summary>Clean, frontend-facing view of a series. Empty upstream values ("", "false", whitespace) are null here.</summary>
public sealed record SeriesDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string? Description { get; init; }
    public required IReadOnlyList<string> Cast { get; init; }
    public required IReadOnlyList<GenreDto> Genres { get; init; }
    public required SeriesImagesDto Images { get; init; }
    public required SeriesVideosDto Videos { get; init; }

    /// <summary>From upstream <c>seiresCDNWebLink</c>, falling back to <c>seiresCDN</c>.</summary>
    public required string? StreamUrl { get; init; }

    /// <summary>From upstream <c>seriesYT</c>. May be a full URL or a bare video ID.</summary>
    public required string? YoutubeUrl { get; init; }

    /// <summary>VMAP ad tag from <c>adsManager.tag</c>.</summary>
    public required string? AdsTag { get; init; }

    public required bool DrmEnabled { get; init; }
    public required bool IsLive { get; init; }
    public required int EpisodeCount { get; init; }

    /// <summary>"asc" or "desc".</summary>
    public required string EpisodeSortOrder { get; init; }

    public required string? SeriesType { get; init; }
    public required string? Day { get; init; }
    public required string? Time { get; init; }
    public required string? ReleaseDate { get; init; }
    public required string? Duration { get; init; }
    public required string? SpriteUrl { get; init; }
}

public sealed record GenreDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string? Description { get; init; }
    public required ImageDto? Image { get; init; }
}

public sealed record SeriesImagesDto
{
    public required ImageDto? Poster { get; init; }
    public required ImageDto? CoverMobile { get; init; }
    public required ImageDto? CoverDesktop { get; init; }
    public required ImageDto? CoverBig { get; init; }
    public required ImageDto? CoverExtra { get; init; }
    public required ImageDto? Logo { get; init; }
}

/// <summary>An absolute image URL plus its intrinsic size when the filename encodes it (e.g. "280x400").</summary>
public sealed record ImageDto
{
    public required string Url { get; init; }
    public required int? Width { get; init; }
    public required int? Height { get; init; }
}

public sealed record SeriesVideosDto
{
    public required VideoDto? Trailer { get; init; }
    public required VideoDto? Stream { get; init; }
    public required VideoDto? Ost { get; init; }
    public required VideoDto? Youtube { get; init; }
}

public sealed record VideoDto
{
    public required string Url { get; init; }
    public required VideoType Type { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<VideoType>))]
public enum VideoType
{
    [JsonStringEnumMemberName("hls")]
    Hls,

    [JsonStringEnumMemberName("youtube")]
    Youtube,

    [JsonStringEnumMemberName("mp4")]
    Mp4,
}
