using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HackerNews.Windows.Models;
using HackerNews.Windows.Services;
using HackerNews.Windows.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace HackerNews.Windows.Views;

public sealed partial class MainPage : Page
{
    private static readonly string[] BlockedHosts =
    [
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "google-analytics.com",
        "adnxs.com",
        "outbrain.com",
        "taboola.com",
        "criteo.com",
        "amazon-adsystem.com",
        "quantserve.com",
        "scorecardresearch.com",
        "rubiconproject.com",
        "sharethrough.com",
        "moatads.com",
    ];

    private readonly HNAuthManager _authManager = new();
    private bool _isSidebarVisible = true;
    private bool _webViewInitialized;
    private bool _loaded;
    private bool _syncingFilterControls;
    private Uri? _lastNavigatedUri;

    public MainPage()
    {
        InitializeComponent();

        ViewModel = new FeedViewModel();
        ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
        _authManager.PropertyChanged += AuthManagerOnPropertyChanged;

        DetailWebView.CoreWebView2Initialized += DetailWebView_CoreWebView2Initialized;
        DetailWebView.NavigationStarting += DetailWebView_NavigationStarting;
        DetailWebView.NavigationCompleted += DetailWebView_NavigationCompleted;

        Unloaded += MainPage_Unloaded;
    }

    public FeedViewModel ViewModel { get; }
    public UIElement AppTitleBarElement => AppTitleBarHost;

    private void MainPage_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        _authManager.PropertyChanged -= AuthManagerOnPropertyChanged;

        if (DetailWebView.CoreWebView2 is not null)
        {
            DetailWebView.CoreWebView2.WebResourceRequested -= CoreWebView2_WebResourceRequested;
            DetailWebView.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
            DetailWebView.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
        }
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;

        SyncFilterSelectionsFromViewModel();
        SyncViewModeButtonsFromViewModel();

        await EnsureWebViewInitializedAsync();
        await _authManager.RestoreSessionAsync();
        ViewModel.SyncAuthState(_authManager);
        await ApplyAuthCookieAsync();

        if (ViewModel.AutoCheckForUpdates)
        {
            _ = ViewModel.CheckForUpdatesAsync();
        }

        await ViewModel.LoadFeedAsync();
    }

    private async Task EnsureWebViewInitializedAsync()
    {
        if (_webViewInitialized)
        {
            return;
        }

        await DetailWebView.EnsureCoreWebView2Async();
        _webViewInitialized = DetailWebView.CoreWebView2 is not null;
    }

    private async Task ApplyAuthCookieAsync()
    {
        await EnsureWebViewInitializedAsync();
        if (DetailWebView.CoreWebView2 is null)
        {
            return;
        }

        var cookieManager = DetailWebView.CoreWebView2.CookieManager;
        cookieManager.DeleteCookiesWithDomainAndPath("user", ".news.ycombinator.com", "/");
        cookieManager.DeleteCookiesWithDomainAndPath("user", "news.ycombinator.com", "/");

        if (!_authManager.IsLoggedIn || string.IsNullOrWhiteSpace(_authManager.CurrentCookieValue))
        {
            return;
        }

        var cookie = cookieManager.CreateCookie("user", _authManager.CurrentCookieValue, ".news.ycombinator.com", "/");
        cookie.IsHttpOnly = true;
        cookie.IsSecure = true;
        cookieManager.AddOrUpdateCookie(cookie);
    }

    private async Task NavigateCurrentDetailAsync(bool forceReload = false)
    {
        if (!ViewModel.ShowBrowserSurface || ViewModel.CurrentExternalUri is null)
        {
            _lastNavigatedUri = null;
            return;
        }

        await EnsureWebViewInitializedAsync();
        if (DetailWebView.CoreWebView2 is null)
        {
            return;
        }

        var targetUri = ViewModel.CurrentExternalUri;
        var shouldNavigate = forceReload || _lastNavigatedUri != targetUri;
        if (!shouldNavigate)
        {
            return;
        }

        _lastNavigatedUri = targetUri;
        ViewModel.MarkDetailLoadingStarted();
        DetailWebView.CoreWebView2.Navigate(targetUri.AbsoluteUri);
    }

    private async void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(FeedViewModel.SelectedStory):
            case nameof(FeedViewModel.ViewingUserProfileUri):
            case nameof(FeedViewModel.PreferArticleView):
            case nameof(FeedViewModel.ShowingSettings):
                SyncViewModeButtonsFromViewModel();
                await NavigateCurrentDetailAsync();
                break;

            case nameof(FeedViewModel.CurrentExternalUri):
                await NavigateCurrentDetailAsync();
                break;

            case nameof(FeedViewModel.TextScale):
                if (_webViewInitialized)
                {
                    await ApplyTextScaleToWebViewAsync();
                }
                break;

            case nameof(FeedViewModel.ContentType):
            case nameof(FeedViewModel.DisplaySort):
            case nameof(FeedViewModel.DateRange):
                SyncFilterSelectionsFromViewModel();
                break;
        }
    }

    private async void AuthManagerOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        ViewModel.SyncAuthState(_authManager);

        if (e.PropertyName is nameof(HNAuthManager.CurrentCookieValue) or nameof(HNAuthManager.IsLoggedIn))
        {
            await ApplyAuthCookieAsync();
        }
    }

    private async void ToggleSidebarButton_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarVisible = !_isSidebarVisible;
        SidebarColumn.Width = _isSidebarVisible ? new GridLength(375) : new GridLength(0);
        await Task.CompletedTask;
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadFeedAsync();
        await NavigateCurrentDetailAsync(forceReload: true);
    }

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.NavigateHome();
        StoriesListView.SelectedItem = null;
    }

    private void BookmarkButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedStory is not null)
        {
            ViewModel.ToggleBookmark(ViewModel.SelectedStory);
        }
    }

    private void ShareButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentExternalUri is null)
        {
            return;
        }

        var dataPackage = new DataPackage();
        dataPackage.SetText(ViewModel.CurrentExternalUri.AbsoluteUri);
        Clipboard.SetContent(dataPackage);
        ViewModel.UpdateStatus = "Link copied to clipboard.";
    }

    private async void OpenBrowserButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentExternalUri is not null)
        {
            await Launcher.LaunchUriAsync(ViewModel.CurrentExternalUri);
        }
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ShowSettings();
    }

    private void SubmitButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ViewingUserProfileUri = new Uri("https://news.ycombinator.com/submit");
    }

    private void AccountButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_authManager.Username))
        {
            return;
        }

        ViewModel.ViewingUserProfileUri = new Uri($"https://news.ycombinator.com/user?id={Uri.EscapeDataString(_authManager.Username)}");
    }

    private async void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        await _authManager.LogoutAsync();
        ViewModel.SyncAuthState(_authManager);
        await ApplyAuthCookieAsync();
        await NavigateCurrentDetailAsync(forceReload: true);
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new LoginDialog(_authManager)
        {
            XamlRoot = XamlRoot
        };

        _ = await dialog.ShowAsync();
        ViewModel.SyncAuthState(_authManager);
        await ApplyAuthCookieAsync();
        await NavigateCurrentDetailAsync(forceReload: true);
    }

    private async void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (!string.IsNullOrWhiteSpace(sender.Text))
        {
            await ViewModel.SearchStoriesAsync();
        }
    }

    private async void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.ClearSearchAsync();
    }

    private async void RetryButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.RetryAsync();
    }

    private async void StoriesListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue)
        {
            return;
        }

        if (args.Item is HNItem item)
        {
            await ViewModel.LoadMoreIfNeededAsync(item);
        }
    }

    private void UsernameLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not HyperlinkButton { Tag: string username } || string.IsNullOrWhiteSpace(username))
        {
            return;
        }

        ViewModel.ViewingUserProfileUri = new Uri($"https://news.ycombinator.com/user?id={Uri.EscapeDataString(username)}");
    }

    private void PostViewButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.PreferArticleView = true;
        SyncViewModeButtonsFromViewModel();
    }

    private void CommentsViewButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.PreferArticleView = false;
        SyncViewModeButtonsFromViewModel();
    }

    private void ResetTextScaleButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetTextScale();
    }

    private async void CheckForUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.CheckForUpdatesAsync();
    }

    private async void OpenReleaseButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.UpdateReleaseUrl) &&
            Uri.TryCreate(ViewModel.UpdateReleaseUrl, UriKind.Absolute, out var releaseUri))
        {
            await Launcher.LaunchUriAsync(releaseUri);
        }
    }

    private void DetailWebView_CoreWebView2Initialized(WebView2 sender, CoreWebView2InitializedEventArgs args)
    {
        if (args.Exception is not null || sender.CoreWebView2 is null)
        {
            ViewModel.MarkDetailError(args.Exception?.Message ?? "Failed to initialize WebView2.");
            return;
        }

        var core = sender.CoreWebView2;
        core.Settings.AreDevToolsEnabled = true;
        core.Settings.AreDefaultContextMenusEnabled = true;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;

        core.WebResourceRequested += CoreWebView2_WebResourceRequested;
        core.NewWindowRequested += CoreWebView2_NewWindowRequested;
        core.WebMessageReceived += CoreWebView2_WebMessageReceived;
        core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
    }

    private void DetailWebView_NavigationStarting(WebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        ViewModel.MarkDetailLoadingStarted();
    }

    private async void DetailWebView_NavigationCompleted(WebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (!args.IsSuccess)
        {
            ViewModel.MarkDetailError(args.WebErrorStatus.ToString());
            return;
        }

        try
        {
            if (sender.CoreWebView2 is not null)
            {
                await sender.CoreWebView2.ExecuteScriptAsync(GetScrollObserverScript());
                await sender.CoreWebView2.ExecuteScriptAsync(GetInjectCssScript(ToolbarHideCss));

                if (Uri.TryCreate(sender.Source?.AbsoluteUri, UriKind.Absolute, out var currentUri) &&
                    currentUri.Host.Contains("ycombinator.com", StringComparison.OrdinalIgnoreCase))
                {
                    var path = currentUri.AbsolutePath;
                    if (path.Equals("/item", StringComparison.OrdinalIgnoreCase) ||
                        path.Equals("/user", StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("/submit", StringComparison.OrdinalIgnoreCase))
                    {
                        await sender.CoreWebView2.ExecuteScriptAsync(GetInjectCssScript(FormStylingCss));
                    }
                }

                await ApplyTextScaleToWebViewAsync();
            }

            ViewModel.MarkDetailLoadingCompleted();
        }
        catch (Exception ex)
        {
            ViewModel.MarkDetailError(ex.Message);
        }
    }

    private void CoreWebView2_NewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        if (!ViewModel.PopUpBlockingEnabled)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(args.Uri))
        {
            sender.Navigate(args.Uri);
        }

        args.Handled = true;
    }

    private void CoreWebView2_WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        var value = args.TryGetWebMessageAsString();
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var progress))
        {
            ViewModel.ScrollProgress = Math.Clamp(progress, 0, 1);
        }
    }

    private void CoreWebView2_WebResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        if (!ViewModel.AdBlockingEnabled)
        {
            return;
        }

        if (!Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var resourceUri))
        {
            return;
        }

        if (!BlockedHosts.Any(host => resourceUri.Host.Contains(host, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        args.Response = sender.Environment.CreateWebResourceResponse(
            null,
            403,
            "Blocked",
            "Content-Type: text/plain");
    }

    public Visibility BoolToVisibility(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public bool InverseBool(bool value) => !value;

    private void SyncFilterSelectionsFromViewModel()
    {
        _syncingFilterControls = true;
        try
        {
            ContentTypeCombo.SelectedIndex = (int)ViewModel.ContentType;
            DisplaySortCombo.SelectedIndex = (int)ViewModel.DisplaySort;
            DateRangeCombo.SelectedIndex = (int)ViewModel.DateRange;
        }
        finally
        {
            _syncingFilterControls = false;
        }
    }

    private void SyncViewModeButtonsFromViewModel()
    {
        PostViewButton.IsChecked = ViewModel.PreferArticleView;
        CommentsViewButton.IsChecked = !ViewModel.PreferArticleView;
    }

    private void ContentTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingFilterControls || ContentTypeCombo.SelectedIndex < 0)
        {
            return;
        }

        ViewModel.ContentType = (HNContentType)ContentTypeCombo.SelectedIndex;
    }

    private void DisplaySortCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingFilterControls || DisplaySortCombo.SelectedIndex < 0)
        {
            return;
        }

        ViewModel.DisplaySort = (HNDisplaySort)DisplaySortCombo.SelectedIndex;
    }

    private void DateRangeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingFilterControls || DateRangeCombo.SelectedIndex < 0)
        {
            return;
        }

        ViewModel.DateRange = (HNDateRange)DateRangeCombo.SelectedIndex;
    }

    private async Task ApplyTextScaleToWebViewAsync()
    {
        if (!_webViewInitialized || DetailWebView.CoreWebView2 is null)
        {
            return;
        }

        var scale = ViewModel.TextScale.ToString(CultureInfo.InvariantCulture);
        await DetailWebView.CoreWebView2.ExecuteScriptAsync(
            $$"""
            (function() {
                document.documentElement.style.zoom = '{{scale}}';
            })();
            """);
    }

    private static string GetInjectCssScript(string css)
    {
        var escaped = css
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal)
            .Replace(Environment.NewLine, "\\n", StringComparison.Ordinal);

        return $$"""
            (function() {
                const id = 'hn-win-css-{{Math.Abs(css.GetHashCode())}}';
                if (document.getElementById(id)) return;
                const style = document.createElement('style');
                style.id = id;
                style.textContent = `{{escaped}}`;
                document.head.appendChild(style);
            })();
            """;
    }

    private static string GetScrollObserverScript()
    {
        return """
            (function() {
                if (window.__hnScrollObserverInstalled) return;
                window.__hnScrollObserverInstalled = true;

                function reportScroll() {
                    const scrollTop = window.pageYOffset || document.documentElement.scrollTop || document.body.scrollTop || 0;
                    const docHeight = Math.max(
                        document.body.scrollHeight || 0,
                        document.documentElement.scrollHeight || 0,
                        document.body.offsetHeight || 0,
                        document.documentElement.offsetHeight || 0
                    );
                    const winHeight = window.innerHeight || document.documentElement.clientHeight || 0;
                    const maxScroll = Math.max(docHeight - winHeight, 1);
                    const progress = Math.min(Math.max(scrollTop / maxScroll, 0), 1);
                    chrome.webview.postMessage(progress.toString());
                }

                window.addEventListener('scroll', reportScroll, { passive: true });
                window.addEventListener('resize', reportScroll, { passive: true });
                reportScroll();
            })();
            """;
    }

    private const string ToolbarHideCss =
        """
        #hnmain > tbody > tr:first-child { display: none !important; }
        #hnmain > tbody > tr:nth-child(2) { display: none !important; }
        """;

    private const string FormStylingCss =
        """
        body > center > table { width: 100% !important; }
        body {
            font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif !important;
        }
        input[type="text"], input[type="password"], input[type="email"],
        input[type="url"], input[type="number"], input[type="search"],
        textarea, select {
            font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif !important;
            font-size: 13px !important;
            border-radius: 6px !important;
            padding: 6px 10px !important;
            box-sizing: border-box !important;
            outline: none !important;
            border: 1px solid #c8c8c8 !important;
        }
        input[type="submit"] {
            font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif !important;
            font-size: 13px !important;
            font-weight: 600 !important;
            background-color: #f2994a !important;
            color: #111111 !important;
            border: none !important;
            border-radius: 6px !important;
            padding: 6px 16px !important;
            cursor: pointer !important;
        }
        a { color: #f2994a !important; }
        @media (prefers-color-scheme: dark) {
            body,
            body > center > table,
            #hnmain {
                background-color: #111315 !important;
                color: #f0f0f0 !important;
            }
            td, .commtext, .commtext *, font, span, p {
                color: #f0f0f0 !important;
            }
            input[type="text"], input[type="password"], input[type="email"],
            input[type="url"], input[type="number"], input[type="search"],
            textarea, select {
                background-color: #1d2125 !important;
                color: #e5e5e5 !important;
                border: 1px solid #3c3f44 !important;
            }
        }
        """;
}
