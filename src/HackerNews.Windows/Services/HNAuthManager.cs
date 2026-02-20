using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using HackerNews.Windows.Models;

namespace HackerNews.Windows.Services;

public sealed partial class HNAuthManager : ObservableObject
{
    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private int _karma;

    [ObservableProperty]
    private bool _isLoggingIn;

    [ObservableProperty]
    private string? _loginError;

    [ObservableProperty]
    private bool _isResettingPassword;

    [ObservableProperty]
    private string? _resetError;

    [ObservableProperty]
    private bool _resetSuccess;

    [ObservableProperty]
    private string? _currentCookieValue;

    public async Task LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        IsLoggingIn = true;
        LoginError = null;

        try
        {
            var cookieValue = await AuthenticateAsync(username, password, creating: false, cancellationToken);
            var user = await HNService.FetchUserAsync(username, cancellationToken);

            Username = user.Id;
            Karma = user.Karma;
            IsLoggedIn = true;
            CurrentCookieValue = cookieValue;

            AppStateStore.SaveSession(new AuthSession
            {
                Username = user.Id,
                CookieValue = cookieValue
            });
        }
        catch (LoginException ex)
        {
            LoginError = ex.Message;
        }
        catch (Exception ex)
        {
            LoginError = $"Network error: {ex.Message}";
        }
        finally
        {
            IsLoggingIn = false;
        }
    }

    public async Task CreateAccountAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        IsLoggingIn = true;
        LoginError = null;

        try
        {
            var cookieValue = await AuthenticateAsync(username, password, creating: true, cancellationToken);
            var user = await HNService.FetchUserAsync(username, cancellationToken);

            Username = user.Id;
            Karma = user.Karma;
            IsLoggedIn = true;
            CurrentCookieValue = cookieValue;

            AppStateStore.SaveSession(new AuthSession
            {
                Username = user.Id,
                CookieValue = cookieValue
            });
        }
        catch (LoginException ex)
        {
            LoginError = ex.Message;
        }
        catch (Exception ex)
        {
            LoginError = $"Network error: {ex.Message}";
        }
        finally
        {
            IsLoggingIn = false;
        }
    }

    public Task LogoutAsync()
    {
        AppStateStore.DeleteSession();
        IsLoggedIn = false;
        Username = string.Empty;
        Karma = 0;
        CurrentCookieValue = null;
        LoginError = null;
        return Task.CompletedTask;
    }

    public async Task ResetPasswordAsync(string username, CancellationToken cancellationToken = default)
    {
        IsResettingPassword = true;
        ResetError = null;
        ResetSuccess = false;

        try
        {
            var fnid = await FetchFnidAsync(cancellationToken);
            var body = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["fnid"] = fnid,
                ["fnop"] = "forgot-password",
                ["s"] = username,
            });

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://news.ycombinator.com/x")
            {
                Content = body
            };
            using var response = await SharedHttpClient.Instance.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            if (html.Contains("unknown user", StringComparison.OrdinalIgnoreCase))
            {
                throw new LoginException("Unknown user.");
            }

            ResetSuccess = true;
        }
        catch (LoginException ex)
        {
            ResetError = ex.Message;
        }
        catch (Exception ex)
        {
            ResetError = $"Network error: {ex.Message}";
        }
        finally
        {
            IsResettingPassword = false;
        }
    }

    public async Task RestoreSessionAsync(CancellationToken cancellationToken = default)
    {
        var session = AppStateStore.LoadSession();
        if (session is null || string.IsNullOrWhiteSpace(session.Username) || string.IsNullOrWhiteSpace(session.CookieValue))
        {
            return;
        }

        try
        {
            var user = await HNService.FetchUserAsync(session.Username, cancellationToken);
            Username = user.Id;
            Karma = user.Karma;
            IsLoggedIn = true;
            CurrentCookieValue = session.CookieValue;
        }
        catch
        {
            AppStateStore.DeleteSession();
        }
    }

    private async Task<string> FetchFnidAsync(CancellationToken cancellationToken)
    {
        using var response = await SharedHttpClient.Instance.GetAsync("https://news.ycombinator.com/forgot", cancellationToken);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync(cancellationToken);

        var match = FnidRegex().Match(html);
        if (!match.Success)
        {
            throw new LoginException("Unexpected response from server.");
        }

        return match.Groups[1].Value;
    }

    private async Task<string> AuthenticateAsync(string username, string password, bool creating, CancellationToken cancellationToken)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        };

        using var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HackerNews.Windows/1.0");

        var fields = new Dictionary<string, string>
        {
            ["acct"] = username,
            ["pw"] = password,
            ["goto"] = "news"
        };

        if (creating)
        {
            fields["creating"] = "t";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://news.ycombinator.com/login")
        {
            Content = new FormUrlEncodedContent(fields)
        };

        using var response = await client.SendAsync(request, cancellationToken);

        if ((int)response.StatusCode is not (302 or 303))
        {
            throw new LoginException(creating
                ? "Account creation failed. Username may already be taken."
                : "Invalid username or password.");
        }

        if (!response.Headers.TryGetValues("Set-Cookie", out var setCookieValues))
        {
            throw new LoginException("Unexpected response from server.");
        }

        var cookies = new CookieContainer();
        foreach (var header in setCookieValues)
        {
            cookies.SetCookies(new Uri("https://news.ycombinator.com"), header);
        }

        var userCookie = cookies.GetCookies(new Uri("https://news.ycombinator.com"))["user"];
        if (userCookie is null || string.IsNullOrWhiteSpace(userCookie.Value))
        {
            throw new LoginException(creating
                ? "Account creation failed. Username may already be taken."
                : "Invalid username or password.");
        }

        return userCookie.Value;
    }

    [GeneratedRegex("name=[\"']fnid[\"'][^>]*value=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex FnidRegex();
}

file static class SharedHttpClient
{
    public static readonly HttpClient Instance = Build();

    private static HttpClient Build()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HackerNews.Windows/1.0");
        return client;
    }
}

public sealed class LoginException : Exception
{
    public LoginException(string message) : base(message)
    {
    }
}

