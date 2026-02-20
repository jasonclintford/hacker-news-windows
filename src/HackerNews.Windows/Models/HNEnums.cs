using System;

namespace HackerNews.Windows.Models;

public enum HNContentType
{
    All,
    AskHN,
    ShowHN,
    Jobs,
    Comments,
    Bookmarks
}

public static class HNContentTypeExtensions
{
    public static string DisplayName(this HNContentType contentType) =>
        contentType switch
        {
            HNContentType.All => "All",
            HNContentType.AskHN => "Ask",
            HNContentType.ShowHN => "Show",
            HNContentType.Jobs => "Jobs",
            HNContentType.Comments => "Comments",
            HNContentType.Bookmarks => "Bookmarks",
            _ => "All"
        };

    public static string? AlgoliaTag(this HNContentType contentType) =>
        contentType switch
        {
            HNContentType.All => "(story,job,poll)",
            HNContentType.AskHN => "ask_hn",
            HNContentType.ShowHN => "show_hn",
            HNContentType.Jobs => "job",
            HNContentType.Comments => "comment",
            HNContentType.Bookmarks => null,
            _ => "(story,job,poll)"
        };

    public static bool IsAll(this HNContentType contentType) => contentType == HNContentType.All;
    public static bool IsComments(this HNContentType contentType) => contentType == HNContentType.Comments;
    public static bool IsBookmarks(this HNContentType contentType) => contentType == HNContentType.Bookmarks;
}

public enum HNDateRange
{
    Today,
    PastWeek,
    PastMonth,
    AllTime
}

public static class HNDateRangeExtensions
{
    public static string DisplayName(this HNDateRange dateRange) =>
        dateRange switch
        {
            HNDateRange.Today => "Today",
            HNDateRange.PastWeek => "Past Week",
            HNDateRange.PastMonth => "Past Month",
            HNDateRange.AllTime => "All Time",
            _ => "Today"
        };

    public static int? StartTimestamp(this HNDateRange dateRange)
    {
        var now = DateTimeOffset.Now;
        return dateRange switch
        {
            HNDateRange.Today => (int)new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset).ToUnixTimeSeconds(),
            HNDateRange.PastWeek => (int)now.AddDays(-7).ToUnixTimeSeconds(),
            HNDateRange.PastMonth => (int)now.AddMonths(-1).ToUnixTimeSeconds(),
            HNDateRange.AllTime => null,
            _ => null
        };
    }
}

public enum HNDisplaySort
{
    Hot,
    Recent
}

public static class HNDisplaySortExtensions
{
    public static string DisplayName(this HNDisplaySort displaySort) =>
        displaySort switch
        {
            HNDisplaySort.Hot => "Hot",
            HNDisplaySort.Recent => "Recent",
            _ => "Hot"
        };

    public static string AlgoliaEndpoint(this HNDisplaySort displaySort) =>
        displaySort switch
        {
            HNDisplaySort.Hot => "https://hn.algolia.com/api/v1/search",
            HNDisplaySort.Recent => "https://hn.algolia.com/api/v1/search_by_date",
            _ => "https://hn.algolia.com/api/v1/search"
        };
}

