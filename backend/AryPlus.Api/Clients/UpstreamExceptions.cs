namespace AryPlus.Api.Clients;

/// <summary>
/// Base type for upstream failures. Messages are safe to show to clients; the inner exception
/// (which may hold upstream details) is only logged, never returned.
/// </summary>
public class UpstreamException : Exception
{
    public UpstreamException(string message, int? upstreamStatusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        UpstreamStatusCode = upstreamStatusCode;
    }

    /// <summary>HTTP status code upstream answered with, when there was a response at all.</summary>
    public int? UpstreamStatusCode { get; }
}

/// <summary>Upstream answered 404. Mapped to 404.</summary>
public sealed class UpstreamNotFoundException : UpstreamException
{
    public UpstreamNotFoundException(string message)
        : base(message, 404)
    {
    }
}

/// <summary>Upstream did not answer in time. Mapped to 504.</summary>
public sealed class UpstreamTimeoutException : UpstreamException
{
    public UpstreamTimeoutException(string message, Exception? innerException = null)
        : base(message, null, innerException)
    {
    }
}
