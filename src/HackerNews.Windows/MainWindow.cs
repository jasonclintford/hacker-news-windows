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
        Content = new MainPage();
        ConfigureWindow();
    }

    private void ConfigureWindow()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);

        appWindow.Resize(new SizeInt32(1200, 800));
        appWindow.SetIcon(@"Assets\Square44x44Logo.targetsize-24_altform-unplated.png");
    }
}
