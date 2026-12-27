using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace Relay.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsMacOS())
        {
            Console.Error.WriteLine("This Relay desktop build targets macOS.");
            return 1;
        }
        if (args is ["--fixture", .. var fixture])
            return Fixture.RunAsync(fixture).GetAwaiter().GetResult();
        if (args is ["--smoke-ui", var folder]) App.SmokeRoot = folder;
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}

public sealed partial class App : Application
{
    internal static string? SmokeRoot { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                var window = SmokeRoot is { } root
                    ? new MainWindow(new QueueStore(root), root)
                    : new MainWindow();
                desktop.MainWindow = window;
                if (SmokeRoot != null)
                {
                    window.Opened += (_, _) => DispatcherTimer.RunOnce(() =>
                    {
                        bool ready = window.IsVisible && window.UISmokeReady;
                        Console.WriteLine(ready ? "PASS Relay window opened" : "Relay window failed to lay out.");
                        desktop.Shutdown(ready ? 0 : 1);
                    }, TimeSpan.FromMilliseconds(650));
                }
            }
            catch (Exception error)
            {
                if (SmokeRoot != null)
                {
                    Console.Error.WriteLine(error);
                    Dispatcher.UIThread.Post(() => desktop.Shutdown(1));
                }
                else desktop.MainWindow = new Window {
                    Title = "Relay", Width = 500, Height = 160,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Content = new TextBlock {
                        Text = "Relay could not open its download history.\n" + error.Message,
                        Margin = new Thickness(24), TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
