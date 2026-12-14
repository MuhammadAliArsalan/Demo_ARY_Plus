namespace AryPlus.Api.ViewModel;

/// <summary>One entry of the show picker (list of values): a series ID and its display name.</summary>
public sealed record ShowListItemDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
}
