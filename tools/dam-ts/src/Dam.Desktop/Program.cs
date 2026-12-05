using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Dam.Desktop;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--version"])
        {
            Console.WriteLine(typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
            return 0;
        }
        if (args.Length > 0)
        {
            Console.WriteLine("Usage: Dam.Desktop [--help | --version]");
            Console.WriteLine(@"Windows launcher: bin\run_dam.bat [--help | --version]");
            Console.WriteLine("Card previews show the first and last parts of a creature type path.");
            return args is ["--help"] ? 0 : 1;
        }

        return AppBuilder.Configure<DamApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}

public sealed class DamApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Default;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new WorkspaceWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
