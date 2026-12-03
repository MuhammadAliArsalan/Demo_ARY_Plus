namespace AryPlus.Api.Services;

/// <summary>SSRF guard: only absolute http(s) URLs whose host is on the allowlist pass.</summary>
public static class ProxyUrlGuard
{
    /// <summary>
    /// Returns true and the parsed URI when <paramref name="rawUrl"/> is allowed.
    /// A host matches an entry when it equals it, or is a subdomain of it (entry "aryzap.com" allows "vod.aryzap.com").
    /// Userinfo (user:pass@) and non-default ports are rejected.
    /// </summary>
    public static bool TryValidate(string? rawUrl, IReadOnlyCollection<string> allowedHosts, out Uri? uri, out string? rejectionReason)
    {
        uri = null;
        rejectionReason = null;

        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            rejectionReason = "The 'url' query parameter is required.";
            return false;
        }

        bool isAbsolute = Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? parsed);
        if (!isAbsolute || parsed is null)
        {
            rejectionReason = "The 'url' must be an absolute URL.";
            return false;
        }

        bool isHttp = parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeHttp;
        if (!isHttp)
        {
            rejectionReason = "Only http and https URLs can be proxied.";
            return false;
        }

        if (!string.IsNullOrEmpty(parsed.UserInfo))
        {
            rejectionReason = "URLs with credentials cannot be proxied.";
            return false;
        }

        if (!parsed.IsDefaultPort)
        {
            rejectionReason = "URLs with a non-default port cannot be proxied.";
            return false;
        }

        string host = parsed.IdnHost.ToLowerInvariant();
        bool isAllowed = allowedHosts.Any(allowed => HostMatches(host, allowed));
        if (!isAllowed)
        {
            rejectionReason = $"Host '{host}' is not on the proxy allowlist.";
            return false;
        }

        uri = parsed;
        return true;
    }

    private static bool HostMatches(string host, string allowedEntry)
    {
        string allowed = allowedEntry.Trim().TrimEnd('.').ToLowerInvariant();
        if (allowed.Length == 0)
        {
            return false;
        }

        bool exactMatch = host == allowed;
        bool subdomainMatch = host.EndsWith("." + allowed, StringComparison.Ordinal);
        return exactMatch || subdomainMatch;
    }
}
