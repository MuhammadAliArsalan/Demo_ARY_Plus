using System.Text.Json;
using AryPlus.Api.Models;
using AryPlus.Api.Options;
using AryPlus.Api.ViewModel;
using Microsoft.Extensions.Options;

namespace AryPlus.Api.Services;

/// <summary>Pure mapping from upstream records to view models. No I/O, easy to unit test.</summary>
public sealed class SeriesMapper
{
    private static readonly JsonSerializerOptions UpstreamJsonOptions = new(JsonSerializerDefaults.General);

    private readonly AryApiOptions _options;

    public SeriesMapper(IOptions<AryApiOptions> options)
    {
        _options = options.Value;
    }

    private string? SeriesImageBase => ValueNormalizer.Clean(_options.ImageBaseUrl);

    private string? GenreImageBase => ValueNormalizer.Clean(_options.GenreImageBaseUrl) ?? SeriesImageBase;

    public SeriesDto MapSeries(UpstreamSeries source, string requestedId)
    {
        string id = ValueNormalizer.Clean(source.Id) ?? requestedId;
        string title = ValueNormalizer.Clean(source.Title) ?? "Untitled";

        string? streamUrl = ValueNormalizer.Clean(source.SeiresCDNWebLink) ?? ValueNormalizer.Clean(source.SeiresCDN);
        string? youtubeUrl = ValueNormalizer.Clean(source.SeriesYT);

        SeriesImagesDto images = new()
        {
            Poster = MediaUrlBuilder.BuildImage(source.ImagePoster, SeriesImageBase),
            CoverMobile = MediaUrlBuilder.BuildImage(source.ImageCoverMobile, SeriesImageBase),
            CoverDesktop = MediaUrlBuilder.BuildImage(source.ImageCoverDesktop, SeriesImageBase),
            CoverBig = MediaUrlBuilder.BuildImage(source.ImageCoverBig, SeriesImageBase),
            CoverExtra = MediaUrlBuilder.BuildImage(source.ImageCoverExtra, SeriesImageBase),
            Logo = MediaUrlBuilder.BuildImage(source.Logo, SeriesImageBase),
        };

        SeriesVideosDto videos = new()
        {
            Trailer = MediaUrlBuilder.BuildVideo(source.Trailer),
            Stream = MediaUrlBuilder.BuildVideo(streamUrl),
            Ost = MediaUrlBuilder.BuildVideo(source.Ost),
            Youtube = MediaUrlBuilder.BuildVideo(youtubeUrl),
        };

        IReadOnlyList<string> cast = MapStringList(source.Cast);
        IReadOnlyList<GenreDto> genres = MapGenres(source.GenreId);

        string episodeSortOrder = NormalizeSort(source.EpisodeSortOrder);

        SeriesDto dto = new()
        {
            Id = id,
            Title = title,
            Description = ValueNormalizer.Clean(source.Description),
            Cast = cast,
            Genres = genres,
            Images = images,
            Videos = videos,
            StreamUrl = streamUrl,
            YoutubeUrl = youtubeUrl,
            AdsTag = ValueNormalizer.Clean(source.AdsManager?.Tag),
            DrmEnabled = source.DrmEnabled ?? false,
            IsLive = source.IsLive ?? false,
            EpisodeCount = source.EpisodeCount ?? 0,
            EpisodeSortOrder = episodeSortOrder,
            SeriesType = ValueNormalizer.Clean(source.SeriesType),
            Day = ValueNormalizer.Clean(source.Day),
            Time = ValueNormalizer.Clean(source.Time),
            ReleaseDate = ValueNormalizer.Clean(source.ReleaseDate),
            Duration = ValueNormalizer.Clean(source.Duration),
            SpriteUrl = ValueNormalizer.Clean(source.SpriteUrl),
        };
        return dto;
    }

    public EpisodePageDto MapEpisodePage(UpstreamEpisodePage source, int requestedPage, string sort)
    {
        List<UpstreamEpisode> upstreamEpisodes = source.Episodes ?? [];
        List<EpisodeDto> items = new(upstreamEpisodes.Count);

        foreach (UpstreamEpisode upstreamEpisode in upstreamEpisodes)
        {
            string? episodeId = ValueNormalizer.Clean(upstreamEpisode.Id);
            if (episodeId is null)
            {
                continue;
            }

            int? number = upstreamEpisode.VideoEpNumber;
            string fallbackTitle = number is null ? "Episode" : $"Episode {number}";

            EpisodeDto episode = new()
            {
                Id = episodeId,
                Number = number,
                Title = ValueNormalizer.Clean(upstreamEpisode.Title) ?? fallbackTitle,
                Thumbnail = MediaUrlBuilder.BuildImage(upstreamEpisode.ImagePath, SeriesImageBase),
                Video = MediaUrlBuilder.BuildVideo(upstreamEpisode.VideoSource),
                DurationSeconds = upstreamEpisode.VideoLength is > 0 ? upstreamEpisode.VideoLength : null,
                DrmEnabled = upstreamEpisode.DrmEnabled ?? false,
                AdsTag = ValueNormalizer.Clean(upstreamEpisode.Tag),
                SpriteUrl = ValueNormalizer.Clean(upstreamEpisode.SpriteUrl),
                NextEpisodeId = ValueNormalizer.Clean(upstreamEpisode.NextEpId),
            };
            items.Add(episode);
        }

        int totalItems = source.TotalEpisodes ?? items.Count;
        int pageSize = source.Limit is > 0 ? source.Limit.Value : Clients.AryApiClient.EpisodePageSize;
        int totalPages = source.TotalPages ?? (int)Math.Ceiling(totalItems / (double)pageSize);
        int page = source.CurrentPage ?? requestedPage;

        EpisodePageDto dto = new()
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            HasNextPage = source.HasNextPage ?? page < totalPages,
            HasPreviousPage = source.HasPreviousPage ?? page > 1,
            Sort = sort,
        };
        return dto;
    }

    public static string NormalizeSort(string? value)
    {
        string? cleaned = ValueNormalizer.Clean(value);
        bool isAscending = string.Equals(cleaned, "asc", StringComparison.OrdinalIgnoreCase);
        return isAscending ? "asc" : "desc";
    }

    private static IReadOnlyList<string> MapStringList(JsonElement element)
    {
        List<string> values = [];

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                string? text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                string? cleaned = ValueNormalizer.Clean(text);
                if (cleaned is not null)
                {
                    values.Add(cleaned);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            string[] parts = (element.GetString() ?? string.Empty).Split(',');
            foreach (string part in parts)
            {
                string? cleaned = ValueNormalizer.Clean(part);
                if (cleaned is not null)
                {
                    values.Add(cleaned);
                }
            }
        }

        return values;
    }

    /// <summary>
    /// <c>genreId</c> is normally an array of genre objects, but may be an array of strings or a
    /// comma-separated string. Unpublished genres are dropped.
    /// </summary>
    private IReadOnlyList<GenreDto> MapGenres(JsonElement element)
    {
        List<GenreDto> genres = [];

        if (element.ValueKind != JsonValueKind.Array)
        {
            IReadOnlyList<string> names = MapStringList(element);
            foreach (string name in names)
            {
                genres.Add(new GenreDto { Id = name, Title = name, Description = null, Image = null });
            }
            return genres;
        }

        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                string? name = ValueNormalizer.Clean(item.GetString());
                if (name is not null)
                {
                    genres.Add(new GenreDto { Id = name, Title = name, Description = null, Image = null });
                }
                continue;
            }

            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            UpstreamGenre? upstreamGenre = item.Deserialize<UpstreamGenre>(UpstreamJsonOptions);
            if (upstreamGenre is null || upstreamGenre.Published == false)
            {
                continue;
            }

            string? title = ValueNormalizer.Clean(upstreamGenre.Title);
            if (title is null)
            {
                continue;
            }

            GenreDto genre = new()
            {
                Id = ValueNormalizer.Clean(upstreamGenre.Id) ?? title,
                Title = title,
                Description = ValueNormalizer.Clean(upstreamGenre.Description),
                Image = MediaUrlBuilder.BuildImage(upstreamGenre.Image, GenreImageBase),
            };
            genres.Add(genre);
        }

        return genres;
    }
}
