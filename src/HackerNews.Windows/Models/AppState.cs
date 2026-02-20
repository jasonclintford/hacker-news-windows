using System.Collections.Generic;

namespace HackerNews.Windows.Models;

public sealed class AppState
{
    public bool PreferArticleView { get; set; } = true;
    public bool AdBlockingEnabled { get; set; } = true;
    public bool PopUpBlockingEnabled { get; set; } = true;
    public double TextScale { get; set; } = 1.0;
    public List<HNItem> BookmarkedItems { get; set; } = [];
    public bool AutoCheckForUpdates { get; set; } = true;
}

public sealed class AuthSession
{
    public string Username { get; set; } = string.Empty;
    public string CookieValue { get; set; } = string.Empty;
}

public sealed class OptionItem<T>
{
    public OptionItem(T value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public T Value { get; }
    public string DisplayName { get; }
}

