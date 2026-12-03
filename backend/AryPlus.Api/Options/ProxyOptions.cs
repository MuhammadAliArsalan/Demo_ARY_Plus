using System.ComponentModel.DataAnnotations;

namespace AryPlus.Api.Options;

/// <summary>CORS settings. Bound from the "Cors" section.</summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "Frontend";

    public string[] AllowedOrigins { get; set; } = [];
}

/// <summary>Shared shape for the stream and image proxies: an on/off switch plus a host allowlist.</summary>
public abstract class AllowlistProxyOptions
{
    public bool Enabled { get; set; }

    /// <summary>Exact hosts (or parent domains) that the proxy may fetch from. Anything else is rejected (SSRF guard).</summary>
    public string[] AllowedHosts { get; set; } = [];
}

/// <summary>HLS proxy settings. Bound from the "StreamProxy" section.</summary>
public sealed class StreamProxyOptions : AllowlistProxyOptions
{
    public const string SectionName = "StreamProxy";
}

/// <summary>Image proxy settings. Bound from the "ImageProxy" section.</summary>
public sealed class ImageProxyOptions : AllowlistProxyOptions
{
    public const string SectionName = "ImageProxy";
}

/// <summary>Per-client-IP fixed window limit for /api/stream and /api/image. Bound from "RateLimit".</summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";
    public const string ProxyPolicyName = "proxy";

    // HLS playback fetches roughly one segment per 10s per player, plus playlists; 600/min leaves plenty of headroom.
    [Range(1, 100_000)]
    public int PermitLimit { get; set; } = 600;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}

/// <summary>Bound from "ReverseProxy". Enable only when the API sits behind a trusted proxy (e.g. the compose nginx).</summary>
public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    public bool TrustForwardedHeaders { get; set; }
}
