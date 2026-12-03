using AryPlus.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace AryPlus.Api.Controllers;

/// <summary>Shared helpers for /api/stream and /api/image.</summary>
public abstract class MediaProxyControllerBase : ControllerBase
{
    /// <summary>Maps an upstream error status to what we return: client errors pass through, the rest become 502.</summary>
    protected ObjectResult UpstreamStatusProblem(int upstreamStatusCode)
    {
        bool passThrough = upstreamStatusCode is 403 or 404 or 410 or 416;
        int statusCode = passThrough ? upstreamStatusCode : StatusCodes.Status502BadGateway;

        ObjectResult problem = Problem(
            title: "Media host error",
            detail: $"The media host responded with status {upstreamStatusCode}.",
            statusCode: statusCode);
        return problem;
    }

    protected ObjectResult FetchErrorProblem(ProxyFetchResult result)
    {
        int statusCode = result.ErrorStatusCode ?? StatusCodes.Status502BadGateway;
        ObjectResult problem = Problem(title: "Media proxy error", detail: result.ErrorMessage, statusCode: statusCode);
        return problem;
    }

    /// <summary>
    /// Copies status, a safe subset of headers and the body straight to the client.
    /// The body is streamed chunk by chunk and never buffered in memory.
    /// </summary>
    protected async Task<EmptyResult> StreamThroughAsync(HttpResponseMessage upstream, string cacheControl, CancellationToken cancellationToken)
    {
        Response.StatusCode = (int)upstream.StatusCode;

        string? contentType = upstream.Content.Headers.ContentType?.ToString();
        if (contentType is not null)
        {
            Response.ContentType = contentType;
        }

        long? contentLength = upstream.Content.Headers.ContentLength;
        if (contentLength is not null)
        {
            Response.ContentLength = contentLength;
        }

        string? contentRange = upstream.Content.Headers.ContentRange?.ToString();
        if (contentRange is not null)
        {
            Response.Headers.ContentRange = contentRange;
        }

        Response.Headers.AcceptRanges = "bytes";
        Response.Headers.CacheControl = cacheControl;

        await using Stream upstreamBody = await upstream.Content.ReadAsStreamAsync(cancellationToken);
        await upstreamBody.CopyToAsync(Response.Body, 81920, cancellationToken);

        return new EmptyResult();
    }
}
