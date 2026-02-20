using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HackerNews.Windows;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    public static DispatcherQueue MainWindowDispatcher { get; private set; } = DispatcherQueue.GetForCurrentThread();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        MainWindowDispatcher = _window.DispatcherQueue;
        _window.Activate();
    }
}

