using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using HackerNews.Windows.Helpers;
using HackerNews.Windows.Models;
using HackerNews.Windows.Services;

namespace HackerNews.Windows.ViewModels;

public sealed partial class FeedViewModel : ObservableObject
{
    private readonly ObservableCollection<HNItem> _stories = [];
    private readonly ObservableCollection<HNItem> _bookmarkedItems = [];
    private CancellationTokenSource? _currentLoadCts;
    private CancellationTokenSource? _loadingIndicatorCts;
    private int _currentPage;
    private bool _hasMore;
    private bool _isFetchingMore;
    private bool _suppressSelectionReset;

    public FeedViewModel()
    {
        _stories.CollectionChanged += OnStoriesChanged;
        _bookmarkedItems.CollectionChanged += OnBookmarksChanged;

        var state = AppStateStore.LoadState();
        foreach (var bookmarkedItem in state.BookmarkedItems)
        {
            _bookmarkedItems.Add(bookmarkedItem);
        }

        PreferArticleView = state.PreferArticleView;
        AdBlockingEnabled = state.AdBlockingEnabled;
        PopUpBlockingEnabled = state.PopUpBlockingEnabled;
        TextScale = ClampTextScale(state.TextScale);
        AutoCheckForUpdates = state.AutoCheckForUpdates;

        ContentTypeOptions = Enum.GetValues<HNContentType>()
            .Select(type => new OptionItem<HNContentType>(type, type.DisplayName()))
            .ToList();
        DisplaySortOptions = Enum.GetValues<HNDisplaySort>()
            .Select(sort => new OptionItem<HNDisplaySort>(sort, sort.DisplayName()))
            .ToList();
        DateRangeOptions = Enum.GetValues<HNDateRange>()
            .Select(range => new OptionItem<HNDateRange>(range, range.DisplayName()))
            .ToList();
    }

    public ObservableCollection<HNItem> Stories => _stories;

    public IReadOnlyList<OptionItem<HNContentType>> ContentTypeOptions { get; }
    public IReadOnlyList<OptionItem<HNDisplaySort>> DisplaySortOptions { get; }
    public IReadOnlyList<OptionItem<HNDateRange>> DateRangeOptions { get; }

    [ObservableProperty]
    private HNItem? _selectedStory;

    [ObservableProperty]
    private Uri? _viewingUserProfileUri;

    [ObservableProperty]
    private bool _showingSettings;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _showLoadingIndicator;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private HNContentType _contentType = HNContentType.All;

    [ObservableProperty]
    private HNDisplaySort _displaySort = HNDisplaySort.Hot;

    [ObservableProperty]
    private HNDateRange _dateRange = HNDateRange.Today;

    [ObservableProperty]
    private bool _preferArticleView = true;

    [ObservableProperty]
    private bool _adBlockingEnabled = true;

    [ObservableProperty]
    private bool _popUpBlockingEnabled = true;

    [ObservableProperty]
    private double _textScale = 1.0;

    [ObservableProperty]
    private bool _autoCheckForUpdates = true;

    [ObservableProperty]
    private double _scrollProgress;

    [ObservableProperty]
    private bool _isDetailLoading = true;

    [ObservableProperty]
    private string? _detailLoadError;

    public bool HasDetailError => !string.IsNullOrWhiteSpace(DetailLoadError);

    [ObservableProperty]
    private string? _updateStatus;

    [ObservableProperty]
    private string? _updateReleaseUrl;

    public bool HasUpdateReleaseUrl => !string.IsNullOrWhiteSpace(UpdateReleaseUrl);

    [ObservableProperty]
    private bool _isCheckingForUpdates;

    public bool IsSearchActive => !string.IsNullOrWhiteSpace(SearchQuery);
    public bool IsBookmarksView => ContentType.IsBookmarks();
    public bool IsSelectedStoryComment => SelectedStory?.Type == "comment";
    public bool HasSelectedStory => SelectedStory is not null;
    public bool HasProfileTarget => ViewingUserProfileUri is not null;
    public bool ShowStoryPlaceholder => !ShowingSettings && ViewingUserProfileUri is null && SelectedStory is null;
    public bool ShowDetailSurface => ShowingSettings || ViewingUserProfileUri is not null || SelectedStory is not null;
    public bool ShowBrowserSurface => !ShowingSettings && !ShowStoryPlaceholder;
    public bool ShowBookmarkButton => SelectedStory is not null && !ShowingSettings && ViewingUserProfileUri is null;
    public bool ShowSubmitButton => IsLoggedIn;
    public bool ShowUserActions => IsLoggedIn;
    public bool ShowLoginButton => !IsLoggedIn;
    public bool ShowViewToggle => SelectedStory is not null &&
                                  !IsSelectedStoryComment &&
                                  SelectedStory.DisplayUri is not null &&
                                  ViewingUserProfileUri is null &&
                                  !ShowingSettings;

    public bool ShowSidebarNoBookmarks => IsBookmarksView && Stories.Count == 0 && !IsSearchActive;
    public bool ShowSidebarLoadingState => ShowLoadingIndicator && Stories.Count == 0;
    public bool ShowSidebarErrorState => !string.IsNullOrWhiteSpace(ErrorMessage) && Stories.Count == 0;
    public bool ShowSidebarList => !ShowSidebarNoBookmarks && !ShowSidebarLoadingState && !ShowSidebarErrorState;
    public string SidebarLoadingText => ContentType switch
    {
        HNContentType.Comments => "Loading comments...",
        HNContentType.All => "Loading feed...",
        _ => "Loading stories..."
    };

    public string SettingsTextScaleLabel => $"{(int)Math.Round(TextScale * 100)}%";
    public double TinyTextSize => 10 * TextScale;
    public double BodyTextSize => 13 * TextScale;
    public double HeaderTextSize => 15 * TextScale;
    public double PlaceholderIconSize => 48 * TextScale;
    public double PlaceholderTextSize => 17 * TextScale;

    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private int _karma;

    public string AccountLabel => $"{Username} ({Karma})";

    public Uri? CurrentExternalUri
    {
        get
        {
            if (ViewingUserProfileUri is not null)
            {
                return ViewingUserProfileUri;
            }

            if (SelectedStory is null)
            {
                return null;
            }

            if (PreferArticleView && SelectedStory.DisplayUri is not null && !IsSelectedStoryComment)
            {
                return SelectedStory.DisplayUri;
            }

            return SelectedStory.CommentsUri;
        }
    }

    public string StoryHeaderTitle
    {
        get
        {
            if (SelectedStory is null)
            {
                return string.Empty;
            }

            if (SelectedStory.Type == "comment")
            {
                var by = string.IsNullOrWhiteSpace(SelectedStory.By) ? "unknown" : SelectedStory.By;
                var storyTitle = string.IsNullOrWhiteSpace(SelectedStory.StoryTitle) ? "story" : SelectedStory.StoryTitle;
                return $"Comment by {by} on: {storyTitle}";
            }

            var title = string.IsNullOrWhiteSpace(SelectedStory.Title) ? "Untitled" : SelectedStory.Title;
            return string.IsNullOrWhiteSpace(SelectedStory.DisplayDomain)
                ? title
                : $"{title} ({SelectedStory.DisplayDomain})";
        }
    }

    public string StoryHeaderMeta
    {
        get
        {
            if (SelectedStory is null)
            {
                return string.Empty;
            }

            if (SelectedStory.Type == "comment")
            {
                return SelectedStory.TimeAgo;
            }

            var parts = new List<string>();
            if (SelectedStory.Score.HasValue)
            {
                parts.Add($"{SelectedStory.Score.Value} points");
            }

            if (!string.IsNullOrWhiteSpace(SelectedStory.By))
            {
                parts.Add($"by {SelectedStory.By}");
            }

            if (!string.IsNullOrWhiteSpace(SelectedStory.TimeAgo))
            {
                parts.Add(SelectedStory.TimeAgo);
            }

            if (SelectedStory.Descendants.HasValue)
            {
                parts.Add($"{SelectedStory.Descendants.Value} comments");
            }

            return string.Join(" | ", parts);
        }
    }

    public async Task LoadFeedAsync()
    {
        if (IsBookmarksView)
        {
            ApplyStories(FilterBookmarks());
            FinishLoading();
            return;
        }

        CancelCurrentLoads();
        IsLoading = true;
        ErrorMessage = null;
        ApplyStories([]);
        _currentPage = 0;
        _hasMore = false;
        StartLoadingIndicatorDelay();

        var cts = new CancellationTokenSource();
        _currentLoadCts = cts;

        try
        {
            var result = await HNService.FetchFeedAsync(ContentType, DateRange, DisplaySort, page: 0, cancellationToken: cts.Token);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            _hasMore = result.HasMore;
            _currentPage = 1;
            ApplyStories(result.Items);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (!cts.IsCancellationRequested)
            {
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_currentLoadCts, cts))
            {
                _currentLoadCts = null;
            }

            FinishLoading();
        }
    }

    public async Task LoadMoreIfNeededAsync(HNItem currentItem)
    {
        if (IsBookmarksView || _isFetchingMore || !_hasMore)
        {
            return;
        }

        var index = Stories.IndexOf(currentItem);
        if (index < 0 || index < Stories.Count - 5)
        {
            return;
        }

        _isFetchingMore = true;
        try
        {
            var result = await HNService.FetchFeedAsync(ContentType, DateRange, DisplaySort, page: _currentPage);
            _hasMore = result.HasMore;
            _currentPage++;
            AppendStories(result.Items);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _isFetchingMore = false;
        }
    }

    public async Task SearchStoriesAsync()
    {
        var query = SearchQuery.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        if (IsBookmarksView)
        {
            var lowered = query.ToLowerInvariant();
            var localResults = FilterBookmarks()
                .Where(item =>
                    (item.Title?.ToLowerInvariant().Contains(lowered) ?? false) ||
                    (item.By?.ToLowerInvariant().Contains(lowered) ?? false) ||
                    (item.DisplayDomain?.ToLowerInvariant().Contains(lowered) ?? false) ||
                    item.StrippedText.ToLowerInvariant().Contains(lowered))
                .ToList();

            ApplyStories(localResults);
            return;
        }

        CancelCurrentLoads();
        IsLoading = true;
        ErrorMessage = null;
        ApplyStories([]);
        SelectedStory = null;
        ShowLoadingIndicator = false;
        StartLoadingIndicatorDelay();

        var cts = new CancellationTokenSource();
        _currentLoadCts = cts;

        try
        {
            var result = await HNService.SearchStoriesAsync(query, ContentType, DateRange, DisplaySort, cts.Token);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            ApplyStories(result);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            if (!cts.IsCancellationRequested)
            {
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_currentLoadCts, cts))
            {
                _currentLoadCts = null;
            }

            FinishLoading();
        }
    }

    public async Task ClearSearchAsync()
    {
        SearchQuery = string.Empty;
        await LoadFeedAsync();
    }

    public void ToggleBookmark(HNItem item)
    {
        var existing = _bookmarkedItems.FirstOrDefault(bookmark => bookmark.Id == item.Id);
        if (existing is not null)
        {
            _bookmarkedItems.Remove(existing);
        }
        else
        {
            _bookmarkedItems.Insert(0, item);
        }

        SaveState();
        if (IsBookmarksView)
        {
            ApplyStories(FilterBookmarks());
        }

        RaiseDetailStateProperties();
    }

    public bool IsBookmarked(HNItem item) => _bookmarkedItems.Any(bookmark => bookmark.Id == item.Id);

    public async Task RetryAsync()
    {
        await LoadFeedAsync();
    }

    public void IncreaseTextScale()
    {
        TextScale = ClampTextScale(TextScale + 0.1);
    }

    public void DecreaseTextScale()
    {
        TextScale = ClampTextScale(TextScale - 0.1);
    }

    public void ResetTextScale()
    {
        TextScale = 1.0;
    }

    public void MarkDetailLoadingStarted()
    {
        IsDetailLoading = true;
        DetailLoadError = null;
        ScrollProgress = 0;
    }

    public void MarkDetailLoadingCompleted()
    {
        IsDetailLoading = false;
    }

    public void MarkDetailError(string? error)
    {
        DetailLoadError = error;
        IsDetailLoading = false;
    }

    public void SyncAuthState(HNAuthManager authManager)
    {
        IsLoggedIn = authManager.IsLoggedIn;
        Username = authManager.Username;
        Karma = authManager.Karma;
        RaiseDetailStateProperties();
    }

    public async Task CheckForUpdatesAsync()
    {
        IsCheckingForUpdates = true;
        UpdateStatus = null;
        UpdateReleaseUrl = null;

        try
        {
            var currentVersion = typeof(FeedViewModel).Assembly.GetName().Version ?? new Version(1, 0, 0, 0);
            var result = await UpdateService.CheckForUpdatesAsync(currentVersion);
            UpdateStatus = result.Message;
            UpdateReleaseUrl = result.ReleaseUrl;
        }
        catch (Exception ex)
        {
            UpdateStatus = $"Update check failed: {ex.Message}";
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    public void NavigateHome()
    {
        _suppressSelectionReset = true;
        try
        {
            SelectedStory = null;
            ViewingUserProfileUri = null;
            ShowingSettings = false;
        }
        finally
        {
            _suppressSelectionReset = false;
        }

        RaiseDetailStateProperties();
    }

    public void ShowSettings()
    {
        ShowingSettings = true;
    }

    private void ApplyStories(IEnumerable<HNItem> items)
    {
        _stories.Clear();
        var index = 1;
        foreach (var item in items)
        {
            item.Rank = index++;
            _stories.Add(item);
        }

        if (SelectedStory is not null && !_stories.Any(story => story.Id == SelectedStory.Id))
        {
            SelectedStory = null;
        }

        RaiseSidebarStateProperties();
    }

    private void AppendStories(IEnumerable<HNItem> items)
    {
        var index = _stories.Count + 1;
        foreach (var item in items)
        {
            item.Rank = index++;
            _stories.Add(item);
        }

        RaiseSidebarStateProperties();
    }

    private IReadOnlyList<HNItem> FilterBookmarks()
    {
        var startTimestamp = DateRange.StartTimestamp();
        var filtered = startTimestamp.HasValue
            ? _bookmarkedItems.Where(item => (item.Time ?? 0) >= startTimestamp.Value)
            : _bookmarkedItems;

        return filtered.ToList();
    }

    private void StartLoadingIndicatorDelay()
    {
        _loadingIndicatorCts?.Cancel();
        _loadingIndicatorCts = new CancellationTokenSource();

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(150), _loadingIndicatorCts.Token);
                if (!_loadingIndicatorCts.Token.IsCancellationRequested && IsLoading)
                {
                    await App.MainWindowDispatcher.EnqueueAsync(() => ShowLoadingIndicator = true);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private void FinishLoading()
    {
        IsLoading = false;
        _loadingIndicatorCts?.Cancel();
        ShowLoadingIndicator = false;
        RaiseSidebarStateProperties();
    }

    private void CancelCurrentLoads()
    {
        _currentLoadCts?.Cancel();
        _currentLoadCts = null;
        _loadingIndicatorCts?.Cancel();
    }

    private void ResetAndReload()
    {
        NavigateHome();
        _ = LoadFeedAsync();
    }

    private static double ClampTextScale(double value) => Math.Clamp(value, 0.75, 1.5);

    private void SaveState()
    {
        AppStateStore.SaveState(new AppState
        {
            PreferArticleView = PreferArticleView,
            AdBlockingEnabled = AdBlockingEnabled,
            PopUpBlockingEnabled = PopUpBlockingEnabled,
            TextScale = TextScale,
            BookmarkedItems = _bookmarkedItems.ToList(),
            AutoCheckForUpdates = AutoCheckForUpdates,
        });
    }

    partial void OnSelectedStoryChanged(HNItem? value)
    {
        if (_suppressSelectionReset)
        {
            RaiseDetailStateProperties();
            return;
        }

        if (value is not null)
        {
            _suppressSelectionReset = true;
            try
            {
                ViewingUserProfileUri = null;
                ShowingSettings = false;
            }
            finally
            {
                _suppressSelectionReset = false;
            }
        }

        RaiseDetailStateProperties();
    }

    partial void OnViewingUserProfileUriChanged(Uri? value)
    {
        if (_suppressSelectionReset)
        {
            RaiseDetailStateProperties();
            return;
        }

        if (value is not null)
        {
            _suppressSelectionReset = true;
            try
            {
                SelectedStory = null;
                ShowingSettings = false;
            }
            finally
            {
                _suppressSelectionReset = false;
            }
        }

        RaiseDetailStateProperties();
    }

    partial void OnShowingSettingsChanged(bool value)
    {
        if (_suppressSelectionReset)
        {
            RaiseDetailStateProperties();
            return;
        }

        if (value)
        {
            _suppressSelectionReset = true;
            try
            {
                SelectedStory = null;
                ViewingUserProfileUri = null;
            }
            finally
            {
                _suppressSelectionReset = false;
            }
        }

        RaiseDetailStateProperties();
    }

    partial void OnContentTypeChanged(HNContentType oldValue, HNContentType newValue)
    {
        if (oldValue != newValue)
        {
            RaiseSidebarStateProperties();
            ResetAndReload();
        }
    }

    partial void OnDisplaySortChanged(HNDisplaySort oldValue, HNDisplaySort newValue)
    {
        if (oldValue != newValue)
        {
            ResetAndReload();
        }
    }

    partial void OnDateRangeChanged(HNDateRange oldValue, HNDateRange newValue)
    {
        if (oldValue != newValue)
        {
            ResetAndReload();
        }
    }

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(IsSearchActive));
        RaiseSidebarStateProperties();
    }

    partial void OnShowLoadingIndicatorChanged(bool value) => RaiseSidebarStateProperties();

    partial void OnErrorMessageChanged(string? value) => RaiseSidebarStateProperties();

    partial void OnDetailLoadErrorChanged(string? value) => OnPropertyChanged(nameof(HasDetailError));

    partial void OnUpdateReleaseUrlChanged(string? value) => OnPropertyChanged(nameof(HasUpdateReleaseUrl));

    partial void OnPreferArticleViewChanged(bool value)
    {
        SaveState();
        RaiseDetailStateProperties();
    }

    partial void OnAdBlockingEnabledChanged(bool value) => SaveState();

    partial void OnPopUpBlockingEnabledChanged(bool value) => SaveState();

    partial void OnTextScaleChanged(double value)
    {
        SaveState();
        OnPropertyChanged(nameof(SettingsTextScaleLabel));
        OnPropertyChanged(nameof(TinyTextSize));
        OnPropertyChanged(nameof(BodyTextSize));
        OnPropertyChanged(nameof(HeaderTextSize));
        OnPropertyChanged(nameof(PlaceholderIconSize));
        OnPropertyChanged(nameof(PlaceholderTextSize));
    }

    partial void OnAutoCheckForUpdatesChanged(bool value) => SaveState();

    partial void OnIsLoggedInChanged(bool value) => RaiseDetailStateProperties();

    partial void OnUsernameChanged(string value)
    {
        OnPropertyChanged(nameof(AccountLabel));
        RaiseDetailStateProperties();
    }

    partial void OnKarmaChanged(int value)
    {
        OnPropertyChanged(nameof(AccountLabel));
        RaiseDetailStateProperties();
    }

    private void OnStoriesChanged(object? sender, NotifyCollectionChangedEventArgs e) => RaiseSidebarStateProperties();

    private void OnBookmarksChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        SaveState();
        RaiseSidebarStateProperties();
    }

    private void RaiseSidebarStateProperties()
    {
        OnPropertyChanged(nameof(ShowSidebarNoBookmarks));
        OnPropertyChanged(nameof(ShowSidebarLoadingState));
        OnPropertyChanged(nameof(ShowSidebarErrorState));
        OnPropertyChanged(nameof(ShowSidebarList));
        OnPropertyChanged(nameof(SidebarLoadingText));
        OnPropertyChanged(nameof(IsBookmarksView));
    }

    private void RaiseDetailStateProperties()
    {
        OnPropertyChanged(nameof(HasSelectedStory));
        OnPropertyChanged(nameof(HasProfileTarget));
        OnPropertyChanged(nameof(ShowStoryPlaceholder));
        OnPropertyChanged(nameof(ShowDetailSurface));
        OnPropertyChanged(nameof(ShowBrowserSurface));
        OnPropertyChanged(nameof(ShowBookmarkButton));
        OnPropertyChanged(nameof(ShowSubmitButton));
        OnPropertyChanged(nameof(ShowUserActions));
        OnPropertyChanged(nameof(ShowLoginButton));
        OnPropertyChanged(nameof(ShowViewToggle));
        OnPropertyChanged(nameof(IsSelectedStoryComment));
        OnPropertyChanged(nameof(CurrentExternalUri));
        OnPropertyChanged(nameof(StoryHeaderTitle));
        OnPropertyChanged(nameof(StoryHeaderMeta));
    }
}
