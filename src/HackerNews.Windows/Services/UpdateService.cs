using System;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HackerNews.Windows.Services;

public static class UpdateService
{
    private static readonly HttpClient Http = BuildClient();

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync("https://api.github.com/repos/IronsideXXVI/Hacker-News/releases/latest", cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<GitHubRelease>(stream, cancellationToken: cancellationToken)
                      ?? throw new InvalidOperationException("Unable to parse GitHub release response.");

        var latestVersion = ParseTagVersion(payload.TagName);
        if (latestVersion is null)
        {
            return new UpdateCheckResult(false, "Could not parse latest release version.", payload.HtmlUrl);
        }

        var isUpdateAvailable = latestVersion > currentVersion;
        var message = isUpdateAvailable
            ? $"Update available: {latestVersion}"
            : $"You're up to date ({currentVersion}).";

        return new UpdateCheckResult(isUpdateAvailable, message, payload.HtmlUrl);
    }

    private static HttpClient BuildClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HackerNews.Windows/1.0");
        return client;
    }

    private static Version? ParseTagVersion(string? tagName)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return null;
        }

        var cleaned = tagName.Trim().TrimStart('v', 'V');
        return Version.TryParse(cleaned, out var version) ? version : null;
    }

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; init; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; init; }
    }
}

public sealed record UpdateCheckResult(bool IsUpdateAvailable, string Message, string? ReleaseUrl);

