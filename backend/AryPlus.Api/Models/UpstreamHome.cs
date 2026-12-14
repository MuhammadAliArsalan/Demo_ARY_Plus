using System.Text.Json;
using System.Text.Json.Serialization;

namespace AryPlus.Api.Models;

/// <summary>
/// Raw shape of <c>GET https://be.aryplus.tv/api/v2/homev2/v2/:builderId/:country</c>, the call the aryplus.tv
/// home page makes. Each entry of <c>home.homeData</c> is one rail ("DRAMAS", "MOVIES", ...).
/// </summary>
public sealed record UpstreamHomeResponse
{
    [JsonPropertyName("home")]
    public UpstreamHome? Home { get; init; }
}

public sealed record UpstreamHome
{
    [JsonPropertyName("homeData")]
    public List<UpstreamHomeRail>? HomeData { get; init; }
}

public sealed record UpstreamHomeRail
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Name { get; init; }

    [JsonPropertyName("type")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Type { get; init; }

    /// <summary>
    /// For "Category" rails an object <c>{ series: [...], countryCode }</c>; other rail types use other shapes
    /// (or an empty array), so it is kept as raw JSON and read in <c>ShowListService</c>.
    /// </summary>
    [JsonPropertyName("data")]
    public JsonElement Data { get; init; }
}

/// <summary>A series as it appears inside a home rail. Only the fields the show list needs.</summary>
public sealed record UpstreamHomeSeries
{
    [JsonPropertyName("_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Id { get; init; }

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Title { get; init; }

    /// <summary>Usually absent in rail items; when present, anything but "published" is dropped.</summary>
    [JsonPropertyName("status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Status { get; init; }
}
