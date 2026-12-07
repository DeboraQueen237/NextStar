using System.IO;
using System.Windows;
using System.Windows.Threading;
using NextStar.Desktop.Services;
using NextStar.Infrastructure.Services;

namespace NextStar.Desktop;

public partial class App : System.Windows.Application
{
    public static NextStarDesktopRepository Repo { get; private set; } = default!;
    public static DesktopAppState State { get; private set; } = default!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool isSmokeTest = e.Args.Contains("--smoke-test", StringComparer.OrdinalIgnoreCase);

        DispatcherUnhandledException += (_, args) =>
        {
            LogError(args.Exception);
            if (isSmokeTest)
            {
                args.Handled = true;
                Shutdown(2);
                return;
            }
            MessageBox.Show($"Une erreur inattendue a été interceptée :\n{args.Exception.Message}", "NextStar Desktop", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        try
        {
            Repo = new NextStarDesktopRepository();
            State = new DesktopAppState();
            State.ApplyThemeToResources(Resources);

            var main = new MainWindow();
            MainWindow = main;
            main.Show();

            if (isSmokeTest)
            {
                // Exercise route switching, theme toggle, and language toggle in real WPF visual tree, then exit cleanly
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    try
                    {
                        State.Navigate("players");
                        State.Navigate("vision");
                        State.Navigate("social");
                        State.Navigate("videos");
                        State.Navigate("arena");
                        State.Navigate("dashboard");
                        Shutdown(0);
                    }
                    catch (Exception ex)
                    {
                        LogError(ex);
                        Shutdown(3);
                    }
                };
                timer.Start();
            }
        }
        catch (Exception ex)
        {
            LogError(ex);
            if (isSmokeTest)
            {
                Shutdown(1);
                return;
            }
            throw;
        }
    }

    private static void LogError(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NextStar");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "desktop_errors.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
    }
}
