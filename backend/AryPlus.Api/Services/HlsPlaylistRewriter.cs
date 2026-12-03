using System.Text;
using System.Text.RegularExpressions;

namespace AryPlus.Api.Services;

/// <summary>
/// Rewrites every URI in an HLS playlist (variant playlists, media segments, and URI="..." attributes
/// on EXT-X-KEY / EXT-X-MAP / EXT-X-MEDIA / EXT-X-I-FRAME-STREAM-INF etc.) so it points back at our proxy.
/// Relative URIs are resolved against the playlist's own URL first.
/// </summary>
public static partial class HlsPlaylistRewriter
{
    [GeneratedRegex("URI=\"(?<uri>[^\"]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex UriAttributeRegex();

    public static bool LooksLikePlaylist(Uri url, string? contentType)
    {
        bool hasPlaylistExtension = url.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)
                                    || url.AbsolutePath.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase);
        bool hasPlaylistContentType = contentType is not null
                                      && contentType.Contains("mpegurl", StringComparison.OrdinalIgnoreCase);
        return hasPlaylistExtension || hasPlaylistContentType;
    }

    /// <param name="playlist">Playlist text.</param>
    /// <param name="playlistUrl">Absolute URL the playlist was fetched from (after redirects).</param>
    /// <param name="proxyPath">Our proxy endpoint, e.g. "/api/stream". The target goes in "?url=".</param>
    public static string Rewrite(string playlist, Uri playlistUrl, string proxyPath)
    {
        StringBuilder output = new(playlist.Length * 2);
        using StringReader reader = new(playlist);

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string trimmed = line.Trim();

            if (trimmed.Length == 0)
            {
                output.Append('\n');
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                // Tag line: only rewrite URI="..." attributes.
                string rewrittenTag = UriAttributeRegex().Replace(line, match =>
                {
                    string originalUri = match.Groups["uri"].Value;
                    string proxied = ToProxyUrl(originalUri, playlistUrl, proxyPath);
                    return $"URI=\"{proxied}\"";
                });
                output.Append(rewrittenTag).Append('\n');
                continue;
            }

            // Non-tag, non-empty line: a segment or variant playlist URI.
            string proxiedUri = ToProxyUrl(trimmed, playlistUrl, proxyPath);
            output.Append(proxiedUri).Append('\n');
        }

        return output.ToString();
    }

    private static string ToProxyUrl(string uri, Uri playlistUrl, string proxyPath)
    {
        // Leave inline data: / skd: (FairPlay) style URIs alone; they are not fetchable over HTTP.
        // Root-relative paths ("/x/seg.ts") are checked first because on Linux Uri.TryCreate
        // parses them as absolute file:// URIs.
        bool isRootRelative = uri.StartsWith('/');
        bool isAbsolute = !isRootRelative && Uri.TryCreate(uri, UriKind.Absolute, out Uri? absoluteCandidate)
                          && absoluteCandidate is not null
                          && absoluteCandidate.Scheme != Uri.UriSchemeHttp
                          && absoluteCandidate.Scheme != Uri.UriSchemeHttps;
        if (isAbsolute)
        {
            return uri;
        }

        Uri resolved = new(playlistUrl, uri);
        string encodedTarget = Uri.EscapeDataString(resolved.AbsoluteUri);
        return $"{proxyPath}?url={encodedTarget}";
    }
}
