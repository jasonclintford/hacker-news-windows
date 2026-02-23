using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;
using Windows.Graphics;

namespace HackerNews.Windows;

public sealed class MainWindow : Window
{
    public MainWindow()
    {
        Title = "Hacker News";
        SystemBackdrop = new MicaBackdrop();
        var mainPage = new MainPage();
        Content = mainPage;
        ConfigureWindow(mainPage);
    }

    private void ConfigureWindow(MainPage mainPage)
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);

        appWindow.Resize(new SizeInt32(1200, 800));
        appWindow.SetIcon(@"Assets\Square44x44Logo.targetsize-24_altform-unplated.png");

        if (!AppWindowTitleBar.IsCustomizationSupported())
        {
            return;
        }

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(mainPage.AppTitleBarElement);

        var titleBar = appWindow.TitleBar;
        titleBar.BackgroundColor = Colors.Transparent;
        titleBar.ForegroundColor = Colors.White;
        titleBar.InactiveBackgroundColor = Colors.Transparent;
        titleBar.InactiveForegroundColor = ColorHelper.FromArgb(255, 180, 180, 180);
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = Colors.White;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveForegroundColor = ColorHelper.FromArgb(255, 160, 160, 160);
        titleBar.ButtonHoverBackgroundColor = ColorHelper.FromArgb(40, 255, 255, 255);
        titleBar.ButtonHoverForegroundColor = Colors.White;
        titleBar.ButtonPressedBackgroundColor = ColorHelper.FromArgb(70, 255, 255, 255);
        titleBar.ButtonPressedForegroundColor = Colors.White;
    }
}
