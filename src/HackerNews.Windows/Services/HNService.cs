using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using HackerNews.Windows.Models;

namespace HackerNews.Windows.Services;

public static class HNService
{
    private const string BaseUrl = "https://hacker-news.firebaseio.com/v0/";
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static async Task<(IReadOnlyList<HNItem> Items, bool HasMore)> FetchFeedAsync(
        HNContentType contentType,
        HNDateRange dateRange,
        HNDisplaySort displaySort,
        int page = 0,
        int hitsPerPage = 30,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildAlgoliaUri(contentType, dateRange, displaySort, page, hitsPerPage, query: null);
        using var response = await Http.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<AlgoliaResponse>(stream, JsonOptions, cancellationToken)
                      ?? throw new InvalidOperationException("Failed to parse Algolia response.");

        var mappedItems = payload.Hits
            .Select(hit => MapHitToItem(hit, contentType))
            .Where(item => item is not null)
            .Cast<HNItem>()
            .ToList();

        return (mappedItems, page + 1 < payload.NbPages);
    }

    public static async Task<IReadOnlyList<HNItem>> SearchStoriesAsync(
        string query,
        HNContentType contentType,
        HNDateRange dateRange,
        HNDisplaySort displaySort,
        CancellationToken cancellationToken = default)
    {
        var uri = BuildAlgoliaUri(contentType, dateRange, displaySort, page: null, hitsPerPage: null, query);
        using var response = await Http.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<AlgoliaResponse>(stream, JsonOptions, cancellationToken)
                      ?? throw new InvalidOperationException("Failed to parse Algolia search response.");

        return payload.Hits
            .Select(hit => MapHitToItem(hit, contentType))
            .Where(item => item is not null)
            .Cast<HNItem>()
            .ToList();
    }

    public static async Task<HNItem> FetchItemAsync(int id, CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync($"{BaseUrl}item/{id}.json", cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var item = await JsonSerializer.DeserializeAsync<HNItem>(stream, JsonOptions, cancellationToken)
                   ?? throw new InvalidOperationException("Failed to parse item response.");
        return item;
    }

    public static async Task<HNUser> FetchUserAsync(string id, CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync($"{BaseUrl}user/{id}.json", cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var user = await JsonSerializer.DeserializeAsync<HNUser>(stream, JsonOptions, cancellationToken)
                   ?? throw new InvalidOperationException("Failed to parse user response.");
        return user;
    }

    private static Uri BuildAlgoliaUri(
        HNContentType contentType,
        HNDateRange dateRange,
        HNDisplaySort displaySort,
        int? page,
        int? hitsPerPage,
        string? query)
    {
        var endpoint = new Uri(displaySort.AlgoliaEndpoint());
        var uriBuilder = new UriBuilder(endpoint);
        var queryBuilder = HttpUtility.ParseQueryString(string.Empty);

        if (page.HasValue)
        {
            queryBuilder["page"] = page.Value.ToString();
        }

        if (hitsPerPage.HasValue)
        {
            queryBuilder["hitsPerPage"] = hitsPerPage.Value.ToString();
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            queryBuilder["query"] = query;
        }

        var tag = contentType.AlgoliaTag();
        if (!string.IsNullOrWhiteSpace(tag))
        {
            queryBuilder["tags"] = tag;
        }

        var startTimestamp = dateRange.StartTimestamp();
        if (startTimestamp.HasValue)
        {
            queryBuilder["numericFilters"] = $"created_at_i>{startTimestamp.Value}";
        }

        uriBuilder.Query = queryBuilder.ToString() ?? string.Empty;
        return uriBuilder.Uri;
    }

    private static HNItem? MapHitToItem(AlgoliaHit hit, HNContentType contentType)
    {
        if (!int.TryParse(hit.ObjectId, out var id))
        {
            return null;
        }

        var type = contentType.IsAll()
            ? hit.InferredType
            : contentType.IsComments() ? "comment" : "story";

        return new HNItem
        {
            Id = id,
            Type = type,
            By = hit.Author,
            Time = hit.CreatedAtUnix,
            Url = hit.Url,
            Title = hit.Title,
            Score = hit.Points,
            Descendants = hit.NumComments,
            Kids = null,
            Text = type == "comment" ? hit.CommentText : hit.StoryText,
            StoryTitle = hit.StoryTitle,
            StoryId = hit.StoryId,
        };
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HackerNews.Windows/1.0");
        return client;
    }

    private sealed class AlgoliaResponse
    {
        [JsonPropertyName("hits")]
        public List<AlgoliaHit> Hits { get; init; } = [];

        [JsonPropertyName("nbPages")]
        public int NbPages { get; init; }
    }

    private sealed class AlgoliaHit
    {
        [JsonPropertyName("objectID")]
        public string ObjectId { get; init; } = string.Empty;

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("url")]
        public string? Url { get; init; }

        [JsonPropertyName("author")]
        public string? Author { get; init; }

        [JsonPropertyName("points")]
        public int? Points { get; init; }

        [JsonPropertyName("num_comments")]
        public int? NumComments { get; init; }

        [JsonPropertyName("created_at_i")]
        public int? CreatedAtUnix { get; init; }

        [JsonPropertyName("story_text")]
        public string? StoryText { get; init; }

        [JsonPropertyName("comment_text")]
        public string? CommentText { get; init; }

        [JsonPropertyName("story_title")]
        public string? StoryTitle { get; init; }

        [JsonPropertyName("story_id")]
        public int? StoryId { get; init; }

        [JsonPropertyName("_tags")]
        public List<string>? Tags { get; init; }

        [JsonIgnore]
        public string InferredType
        {
            get
            {
                if (Tags is null || Tags.Count == 0)
                {
                    return "story";
                }

                if (Tags.Contains("comment", StringComparer.OrdinalIgnoreCase))
                {
                    return "comment";
                }

                if (Tags.Contains("job", StringComparer.OrdinalIgnoreCase))
                {
                    return "job";
                }

                return "story";
            }
        }
    }
}

