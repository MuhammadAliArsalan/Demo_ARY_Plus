using System.Text.RegularExpressions;
using AryPlus.Api.ViewModel;

namespace AryPlus.Api.Services;

/// <summary>Turns upstream image paths and video strings into <see cref="ImageDto"/> / <see cref="VideoDto"/>.</summary>
public static partial class MediaUrlBuilder
{
    // "Poster-Image-280x400-With-Logo_123.webp" -> 280, 400. Bounded to plausible pixel sizes.
    [GeneratedRegex(@"(?<!\d)(?<w>\d{2,5})x(?<h>\d{2,5})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex DimensionsRegex();

    // YouTube IDs are 11 chars of [A-Za-z0-9_-].
    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YoutubeIdRegex();

    /// <summary>
    /// Builds an absolute image URL. Already-absolute upstream values are kept.
    /// Returns null when the value is empty, or when it is relative and no base URL is configured.
    /// </summary>
    public static ImageDto? BuildImage(string? rawPath, string? baseUrl)
    {
        string? path = ValueNormalizer.Clean(rawPath);
        if (path is null)
        {
            return null;
        }

        string? absoluteUrl = ToAbsoluteUrl(path, baseUrl);
        if (absoluteUrl is null)
        {
            return null;
        }

        string fileName = Path.GetFileName(new Uri(absoluteUrl).AbsolutePath);
        (int? width, int? height) = ParseDimensions(fileName);

        ImageDto image = new()
        {
            Url = absoluteUrl,
            Width = width,
            Height = height,
        };
        return image;
    }

    public static (int? Width, int? Height) ParseDimensions(string fileName)
    {
        Match match = DimensionsRegex().Match(fileName);
        if (!match.Success)
        {
            return (null, null);
        }

        int width = int.Parse(match.Groups["w"].Value);
        int height = int.Parse(match.Groups["h"].Value);
        return (width, height);
    }

    /// <summary>
    /// Classifies a video string. Accepts absolute http(s) URLs and bare YouTube IDs; anything else
    /// (e.g. a slug) is not playable and yields null.
    /// </summary>
    public static VideoDto? BuildVideo(string? rawValue)
    {
        string? value = ValueNormalizer.Clean(rawValue);
        if (value is null)
        {
            return null;
        }

        bool isBareYoutubeId = YoutubeIdRegex().IsMatch(value);
        if (isBareYoutubeId)
        {
            return new VideoDto { Url = value, Type = VideoType.Youtube };
        }

        bool isAbsolute = Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
                          && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
        if (!isAbsolute || uri is null)
        {
            return null;
        }

        VideoType type = DetectType(uri);
        VideoDto video = new()
        {
            Url = value,
            Type = type,
        };
        return video;
    }

    private static VideoType DetectType(Uri uri)
    {
        string host = uri.Host.ToLowerInvariant();
        bool isYoutubeHost = host == "youtu.be"
                             || host == "youtube.com"
                             || host.EndsWith(".youtube.com", StringComparison.Ordinal)
                             || host == "youtube-nocookie.com"
                             || host.EndsWith(".youtube-nocookie.com", StringComparison.Ordinal);
        if (isYoutubeHost)
        {
            return VideoType.Youtube;
        }

        string path = uri.AbsolutePath.ToLowerInvariant();
        bool isProgressive = path.EndsWith(".mp4", StringComparison.Ordinal)
                             || path.EndsWith(".m4v", StringComparison.Ordinal)
                             || path.EndsWith(".webm", StringComparison.Ordinal)
                             || path.EndsWith(".mov", StringComparison.Ordinal);
        if (isProgressive)
        {
            return VideoType.Mp4;
        }

        // .m3u8, and the default for ARY's CDN, which only serves HLS.
        return VideoType.Hls;
    }

    private static string? ToAbsoluteUrl(string path, string? baseUrl)
    {
        bool isAlreadyAbsolute = Uri.TryCreate(path, UriKind.Absolute, out Uri? absolute)
                                 && (absolute.Scheme == Uri.UriSchemeHttps || absolute.Scheme == Uri.UriSchemeHttp);
        if (isAlreadyAbsolute && absolute is not null)
        {
            return absolute.ToString();
        }

        string? cleanBase = ValueNormalizer.Clean(baseUrl);
        if (cleanBase is null)
        {
            return null;
        }

        string normalizedBase = cleanBase.EndsWith('/') ? cleanBase : cleanBase + "/";
        string normalizedPath = path.TrimStart('/');

        // Escape each segment (filenames may contain spaces) while keeping the slashes.
        string[] segments = normalizedPath.Split('/');
        string[] escapedSegments = segments.Select(segment => Uri.EscapeDataString(segment)).ToArray();
        string escapedPath = string.Join('/', escapedSegments);

        Uri baseUri = new(normalizedBase);
        Uri combined = new(baseUri, escapedPath);
        return combined.ToString();
    }
}
