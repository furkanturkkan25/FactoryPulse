using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FactoryPulse.Desktop.Services;

namespace FactoryPulse.Desktop;

public partial class App : Application
{
    public static EmbeddedEngine Engine { get; } = new();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            desktop.Exit += async (_, _) => await Engine.StopAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
