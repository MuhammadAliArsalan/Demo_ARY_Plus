namespace AryPlus.Api.ViewModel;

/// <summary>One page of a series' episodes. Upstream page size is fixed at 10.</summary>
public sealed record EpisodePageDto
{
    public required IReadOnlyList<EpisodeDto> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalItems { get; init; }
    public required int TotalPages { get; init; }
    public required bool HasNextPage { get; init; }
    public required bool HasPreviousPage { get; init; }

    /// <summary>"asc" or "desc".</summary>
    public required string Sort { get; init; }
}

public sealed record EpisodeDto
{
    public required string Id { get; init; }
    public required int? Number { get; init; }
    public required string Title { get; init; }
    public required ImageDto? Thumbnail { get; init; }
    public required VideoDto? Video { get; init; }
    public required int? DurationSeconds { get; init; }
    public required bool DrmEnabled { get; init; }
    public required string? AdsTag { get; init; }
    public required string? SpriteUrl { get; init; }
    public required string? NextEpisodeId { get; init; }
}
