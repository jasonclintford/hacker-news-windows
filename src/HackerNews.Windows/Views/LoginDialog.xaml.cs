using System.ComponentModel;
using HackerNews.Windows.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace HackerNews.Windows.Views;

public sealed partial class LoginDialog : ContentDialog
{
    private readonly HNAuthManager _authManager;

    public LoginDialog(HNAuthManager authManager)
    {
        _authManager = authManager;
        InitializeComponent();
        _authManager.PropertyChanged += AuthManagerOnPropertyChanged;
        Unloaded += LoginDialog_Unloaded;
        UpdateUIState();
    }

    private void LoginDialog_Unloaded(object sender, RoutedEventArgs e)
    {
        _authManager.PropertyChanged -= AuthManagerOnPropertyChanged;
    }

    private void AuthManagerOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DispatcherQueue is null)
        {
            return;
        }

        _ = DispatcherQueue.TryEnqueue(() =>
        {
            UpdateUIState();
            if (_authManager.IsLoggedIn)
            {
                Hide();
            }
        });
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        await _authManager.LoginAsync(LoginUsernameBox.Text.Trim(), LoginPasswordBox.Password);
    }

    private async void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        await _authManager.CreateAccountAsync(CreateUsernameBox.Text.Trim(), CreatePasswordBox.Password);
    }

    private async void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        await _authManager.ResetPasswordAsync(ResetUsernameBox.Text.Trim());
    }

    private void UpdateUIState()
    {
        var isBusy = _authManager.IsLoggingIn || _authManager.IsResettingPassword;

        LoginUsernameBox.IsEnabled = !isBusy;
        LoginPasswordBox.IsEnabled = !isBusy;
        CreateUsernameBox.IsEnabled = !isBusy;
        CreatePasswordBox.IsEnabled = !isBusy;
        ResetUsernameBox.IsEnabled = !isBusy;

        LoginErrorText.Text = _authManager.LoginError ?? string.Empty;
        CreateErrorText.Text = _authManager.LoginError ?? string.Empty;

        if (_authManager.ResetSuccess)
        {
            ResetStatusText.Text = "Password reset email sent. Check your inbox.";
            ResetStatusText.Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 16, 124, 16));
        }
        else
        {
            ResetStatusText.Text = _authManager.ResetError ?? string.Empty;
            ResetStatusText.Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 196, 43, 28));
        }

        LoginProgress.Visibility = _authManager.IsLoggingIn ? Visibility.Visible : Visibility.Collapsed;
        CreateProgress.Visibility = _authManager.IsLoggingIn ? Visibility.Visible : Visibility.Collapsed;
        ResetProgress.Visibility = _authManager.IsResettingPassword ? Visibility.Visible : Visibility.Collapsed;
    }
}
