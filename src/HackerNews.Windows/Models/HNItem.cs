using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace HackerNews.Windows.Models;

public sealed class HNItem : IEquatable<HNItem>
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("by")]
    public string? By { get; init; }

    [JsonPropertyName("time")]
    public int? Time { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("score")]
    public int? Score { get; init; }

    [JsonPropertyName("descendants")]
    public int? Descendants { get; init; }

    [JsonPropertyName("kids")]
    public IReadOnlyList<int>? Kids { get; init; }

    [JsonPropertyName("text")]
    public string? Text { get; init; }

    [JsonPropertyName("storyTitle")]
    public string? StoryTitle { get; init; }

    [JsonPropertyName("storyID")]
    public int? StoryId { get; init; }

    [JsonIgnore]
    public int Rank { get; set; }

    [JsonIgnore]
    public Uri? DisplayUri => Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri : null;

    [JsonIgnore]
    public Uri CommentsUri => new($"https://news.ycombinator.com/item?id={Id}");

    [JsonIgnore]
    public string? DisplayDomain
    {
        get
        {
            if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri))
            {
                return null;
            }

            var host = uri.Host;
            return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
        }
    }

    [JsonIgnore]
    public string TimeAgo => RelativeTimeFormatter.ToRelativeTime(Time);

    [JsonIgnore]
    public string StrippedText => HtmlCleaner.Strip(Text);

    [JsonIgnore]
    public string RankText => $"{Rank}.";

    [JsonIgnore]
    public string TitleText => string.IsNullOrWhiteSpace(Title) ? "Untitled" : Title;

    [JsonIgnore]
    public string DomainText => string.IsNullOrWhiteSpace(DisplayDomain) ? string.Empty : $"({DisplayDomain})";

    [JsonIgnore]
    public string ScoreText => Score.HasValue ? $"{Score.Value} points" : string.Empty;

    [JsonIgnore]
    public string DescendantsText => Descendants.HasValue ? $"| {Descendants.Value} comments" : string.Empty;

    [JsonIgnore]
    public string StoryMetadataLine
    {
        get
        {
            var parts = new List<string>();

            if (Score.HasValue)
            {
                parts.Add($"{Score.Value} points");
            }

            if (!string.IsNullOrWhiteSpace(By))
            {
                parts.Add($"by {By}");
            }

            if (!string.IsNullOrWhiteSpace(TimeAgo))
            {
                parts.Add(TimeAgo);
            }

            if (Descendants.HasValue)
            {
                parts.Add($"{Descendants.Value} comments");
            }

            return string.Join(" | ", parts);
        }
    }

    [JsonIgnore]
    public string CommentMetadataLine
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(By))
            {
                return $"{By} | {TimeAgo}";
            }

            return TimeAgo;
        }
    }

    public bool Equals(HNItem? other) => other is not null && other.Id == Id;

    public override bool Equals(object? obj) => obj is HNItem other && Equals(other);

    public override int GetHashCode() => Id.GetHashCode();
}

internal static class HtmlCleaner
{
    private static readonly Regex HtmlRegex = new("<[^>]+>", RegexOptions.Compiled);

    public static string Strip(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var withoutTags = HtmlRegex.Replace(html, string.Empty);
        return WebUtility.HtmlDecode(withoutTags).Replace('\u00A0', ' ').Trim();
    }
}

internal static class RelativeTimeFormatter
{
    public static string ToRelativeTime(int? unixTimestamp)
    {
        if (unixTimestamp is null)
        {
            return string.Empty;
        }

        var timestamp = DateTimeOffset.FromUnixTimeSeconds(unixTimestamp.Value);
        var span = DateTimeOffset.UtcNow - timestamp.ToUniversalTime();
        if (span.TotalSeconds < 0)
        {
            span = TimeSpan.Zero;
        }

        if (span.TotalMinutes < 1)
        {
            return "now";
        }

        if (span.TotalHours < 1)
        {
            return $"{Math.Round(span.TotalMinutes)}m ago";
        }

        if (span.TotalDays < 1)
        {
            return $"{Math.Round(span.TotalHours)}h ago";
        }

        if (span.TotalDays < 30)
        {
            return $"{Math.Round(span.TotalDays)}d ago";
        }

        if (span.TotalDays < 365)
        {
            return $"{Math.Round(span.TotalDays / 30)}mo ago";
        }

        return $"{Math.Round(span.TotalDays / 365)}y ago";
    }
}
