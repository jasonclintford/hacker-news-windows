using System.Text.Json.Serialization;

namespace HackerNews.Windows.Models;

public sealed class HNUser
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("karma")]
    public int Karma { get; init; }

    [JsonPropertyName("created")]
    public int Created { get; init; }

    [JsonPropertyName("about")]
    public string? About { get; init; }
}

