using System.Text.RegularExpressions;
using AryPlus.Api.Options;
using AryPlus.Api.Services;
using AryPlus.Api.ViewModel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace AryPlus.Api.Controllers;

[ApiController]
[Route("api/series")]
[Produces("application/json")]
public sealed partial class SeriesController : ControllerBase
{
    [GeneratedRegex("^[0-9a-fA-F]{24}$")]
    private static partial Regex ObjectIdRegex();

    /// <summary>Response header naming where the show list came from: "upstream" or "fallback".</summary>
    public const string LovSourceHeader = "X-LOV-Source";

    private readonly ISeriesService _seriesService;
    private readonly IShowListService _showListService;
    private readonly AryApiOptions _options;

    public SeriesController(ISeriesService seriesService, IShowListService showListService, IOptions<AryApiOptions> options)
    {
        _seriesService = seriesService;
        _showListService = showListService;
        _options = options.Value;
    }

    /// <summary>List of shows for the picker, sorted by name. The X-LOV-Source header says "upstream" or "fallback".</summary>
    /// <remarks>
    /// Declared before "{id}". Attribute routing also ranks the literal segment "lov" above the "{id}" parameter,
    /// so "lov" is never treated as a series ID.
    /// </remarks>
    [HttpGet("lov")]
    [ProducesResponseType<IReadOnlyList<ShowListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<IReadOnlyList<ShowListItemDto>>> GetShowList(CancellationToken cancellationToken)
    {
        ShowListResult result = await _showListService.GetShowListAsync(cancellationToken);

        int maxAgeSeconds = Math.Max(0, _options.CacheMinutes * 60);
        Response.Headers[LovSourceHeader] = result.Source;
        Response.Headers.CacheControl = $"public, max-age={maxAgeSeconds}";

        return Ok(result.Items);
    }

    /// <summary>Get a series by its 24-character hex ID.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<SeriesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<SeriesDto>> GetSeries(string id, CancellationToken cancellationToken)
    {
        if (!IsValidId(id))
        {
            return InvalidIdProblem(id);
        }

        string normalizedId = id.ToLowerInvariant();
        CachedResult<SeriesDto> result = await _seriesService.GetSeriesAsync(normalizedId, cancellationToken);

        bool notModified = ApplyCacheHeaders(result.ETag);
        if (notModified)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        return Ok(result.Value);
    }

    /// <summary>Get one page (10 items) of a series' episodes.</summary>
    /// <param name="id">Series ID (24 hex chars).</param>
    /// <param name="page">1-based page number.</param>
    /// <param name="sort">"asc" or "desc". Defaults to "desc".</param>
    [HttpGet("{id}/episodes")]
    [ProducesResponseType<EpisodePageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<EpisodePageDto>> GetEpisodes(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] string? sort = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidId(id))
        {
            return InvalidIdProblem(id);
        }

        if (page < 1 || page > 10_000)
        {
            return Problem(
                title: "Invalid page",
                detail: "'page' must be between 1 and 10000.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        bool sortIsValid = sort is null
                           || string.Equals(sort, "asc", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(sort, "desc", StringComparison.OrdinalIgnoreCase);
        if (!sortIsValid)
        {
            return Problem(
                title: "Invalid sort",
                detail: "'sort' must be 'asc' or 'desc'.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        string normalizedId = id.ToLowerInvariant();
        string normalizedSort = SeriesMapper.NormalizeSort(sort);
        CachedResult<EpisodePageDto> result = await _seriesService.GetEpisodesAsync(normalizedId, page, normalizedSort, cancellationToken);

        bool notModified = ApplyCacheHeaders(result.ETag);
        if (notModified)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        return Ok(result.Value);
    }

    private static bool IsValidId(string id) => ObjectIdRegex().IsMatch(id);

    private ObjectResult InvalidIdProblem(string id)
    {
        ObjectResult problem = Problem(
            title: "Invalid series ID",
            detail: $"'{id}' is not a valid series ID. Expected a 24-character hexadecimal string.",
            statusCode: StatusCodes.Status400BadRequest);
        return problem;
    }

    /// <summary>Sets ETag + Cache-Control. Returns true when the client's If-None-Match already matches.</summary>
    private bool ApplyCacheHeaders(string etag)
    {
        int maxAgeSeconds = Math.Max(0, _options.CacheMinutes * 60);
        Response.Headers.ETag = etag;
        Response.Headers.CacheControl = $"public, max-age={maxAgeSeconds}";

        IList<EntityTagHeaderValue> ifNoneMatch = Request.GetTypedHeaders().IfNoneMatch;
        bool matches = ifNoneMatch.Any(tag => tag.Equals(EntityTagHeaderValue.Any) || tag.Compare(new EntityTagHeaderValue(etag), useStrongComparison: false));
        return matches;
    }
}
