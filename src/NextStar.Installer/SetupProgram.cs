using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace NextStar.Installer;

public static class SetupProgram
{
    public const string AppDisplayName = "NextStar Constellation Desktop";
    public const string AppVersion = "3.0.0";
    public const string AppPublisher = "NextStar Football Intelligence";
    public const string MainExeName = "NextStar.Desktop.exe";
    private const string UninstallRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\NextStarDesktop";

    [STAThread]
    public static int Main(string[] args)
    {
        var defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "NextStar");

        if (args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
        {
            var silentUninstall = args.Contains("--silent", StringComparer.OrdinalIgnoreCase);
            if (!silentUninstall)
            {
                var confirm = MessageBox.Show(
                    "Voulez-vous désinstaller NextStar Constellation Desktop de cet ordinateur ?\n(Vos bases SQLite locales dans %LOCALAPPDATA%\\NextStar seront conservées par sécurité.)",
                    "Désinstallation NextStar Desktop",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return 0;
            }
            RunUninstall(defaultDir);
            if (!silentUninstall)
                MessageBox.Show("NextStar Constellation Desktop a été désinstallé avec succès.", "NextStar Desktop", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }

        if (args.Contains("--silent", StringComparer.OrdinalIgnoreCase))
        {
            var targetDir = defaultDir;
            var dirIdx = Array.FindIndex(args, a => a.Equals("--dir", StringComparison.OrdinalIgnoreCase));
            if (dirIdx >= 0 && dirIdx + 1 < args.Length)
                targetDir = args[dirIdx + 1];

            var createShortcuts = !args.Contains("--no-shortcuts", StringComparer.OrdinalIgnoreCase);
            InstallPayloadAsync(targetDir, createDesktopShortcut: createShortcuts, createStartMenuShortcut: createShortcuts, registerUninstall: createShortcuts, progress: null)
                .GetAwaiter().GetResult();
            return 0;
        }

        var app = new Application();
        app.Run(new SetupWizardWindow(defaultDir));
        return 0;
    }

    public static async Task InstallPayloadAsync(
        string installDir,
        bool createDesktopShortcut,
        bool createStartMenuShortcut,
        bool registerUninstall,
        IProgress<(int Pct, string Status)>? progress)
    {
        progress?.Report((8, "Préparation du dossier d'installation Windows Desktop..."));
        Directory.CreateDirectory(installDir);

        // Close running NextStar.Desktop instance if open so files can update cleanly
        foreach (var proc in Process.GetProcessesByName("NextStar.Desktop"))
        {
            try { proc.Kill(); proc.WaitForExit(2000); } catch { }
        }

        var asm = Assembly.GetExecutingAssembly();
        await using var payloadStream = asm.GetManifestResourceStream("NextStar.Payload.zip");
        if (payloadStream is not null)
        {
            progress?.Report((25, "Extraction de l'application native NextStar Constellation Desktop..."));
            await Task.Run(() =>
            {
                using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read);
                int total = Math.Max(1, archive.Entries.Count);
                int current = 0;
                foreach (var entry in archive.Entries)
                {
                    current++;
                    var destinationPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                    if (!destinationPath.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destinationPath);
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                    entry.ExtractToFile(destinationPath, overwrite: true);
                    if (current % 12 == 0 || current == total)
                    {
                        int pct = 25 + (int)Math.Round(current * 55.0 / total);
                        progress?.Report((pct, $"Installation des composants ({current}/{total}) : {entry.Name}"));
                    }
                }
            });
        }
        else
        {
            // Dev fallback: copy adjacent build folder if run directly from IDE build output
            var candidateDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "NextStar.Desktop", "bin", "Release", "net10.0-windows", "win-x64"));
            if (!Directory.Exists(candidateDir))
                candidateDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "NextStar.Desktop", "bin", "Debug", "net10.0-windows", "win-x64"));
            if (!Directory.Exists(candidateDir))
                throw new InvalidOperationException("Archive embarquée NextStar.Payload.zip introuvable. Exécutez installer/build-installer.ps1 pour générer l'installateur complet.");

            CopyDirectory(candidateDir, installDir);
        }

        var installedExe = Path.Combine(installDir, MainExeName);

        // Copy installer itself as uninstaller helper
        var selfPath = Environment.ProcessPath;
        var uninstallerPath = Path.Combine(installDir, "NextStarUninstall.exe");
        if (!string.IsNullOrWhiteSpace(selfPath) && File.Exists(selfPath))
        {
            try { File.Copy(selfPath, uninstallerPath, overwrite: true); } catch { }
        }

        if (createStartMenuShortcut)
        {
            progress?.Report((86, "Création du raccourci dans le Menu Démarrer Windows..."));
            var startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NextStar Desktop");
            Directory.CreateDirectory(startMenuDir);
            CreateWindowsShortcut(Path.Combine(startMenuDir, "NextStar Constellation Desktop.lnk"), installedExe, installDir, "Gestion de Carrière Footballistique & Détection de Talents IA");
        }

        if (createDesktopShortcut)
        {
            progress?.Report((92, "Création du raccourci sur le Bureau Windows..."));
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            CreateWindowsShortcut(Path.Combine(desktopPath, "NextStar Constellation Desktop.lnk"), installedExe, installDir, "Gestion de Carrière Footballistique & Détection de Talents IA");
        }

        if (registerUninstall)
        {
            progress?.Report((96, "Enregistrement dans Applications & Fonctionnalités Windows..."));
            using var key = Registry.CurrentUser.CreateSubKey(UninstallRegistryKey);
            key?.SetValue("DisplayName", AppDisplayName);
            key?.SetValue("DisplayVersion", AppVersion);
            key?.SetValue("Publisher", AppPublisher);
            key?.SetValue("InstallLocation", installDir);
            key?.SetValue("DisplayIcon", installedExe);
            key?.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
            key?.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key?.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        progress?.Report((100, "Installation de NextStar Constellation Desktop terminée avec succès !"));
    }

    private static void RunUninstall(string defaultDir)
    {
        string installDir = defaultDir;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallRegistryKey);
            if (key?.GetValue("InstallLocation") is string regDir && !string.IsNullOrWhiteSpace(regDir))
                installDir = regDir;
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryKey, throwOnMissingSubKey: false);
        }
        catch { }

        foreach (var proc in Process.GetProcessesByName("NextStar.Desktop"))
        {
            try { proc.Kill(); proc.WaitForExit(2000); } catch { }
        }

        try
        {
            var desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NextStar Constellation Desktop.lnk");
            if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

            var startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NextStar Desktop");
            if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, recursive: true);
        }
        catch { }

        try
        {
            if (Directory.Exists(installDir))
            {
                foreach (var file in Directory.GetFiles(installDir, "*", SearchOption.AllDirectories))
                {
                    if (string.Equals(file, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue;
                    try { File.Delete(file); } catch { }
                }
            }
        }
        catch { }
    }

    private static void CreateWindowsShortcut(string shortcutPath, string targetExe, string workingDir, string description)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = targetExe;
            shortcut.WorkingDirectory = workingDir;
            shortcut.Description = description;
            shortcut.IconLocation = $"{targetExe},0";
            shortcut.Save();
        }
        catch { }
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        foreach (var sub in Directory.GetDirectories(sourceDir))
            CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
    }
}

public sealed class SetupWizardWindow : Window
{
    private readonly TextBox dirBox;
    private readonly CheckBox chkDesktop;
    private readonly CheckBox chkStartMenu;
    private readonly CheckBox chkLaunch;
    private readonly ProgressBar progressBar;
    private readonly TextBlock statusLabel;
    private readonly Button installBtn;
    private bool installFinished;

    public SetupWizardWindow(string defaultDir)
    {
        Title = "Assistant d'Installation · NextStar Constellation Desktop v3.0";
        Width = 690;
        Height = 520;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Hex("#06101E");

        var root = new DockPanel();

        // Hero Banner
        var header = new Border
        {
            Padding = new Thickness(26, 22, 26, 20),
            Background = new LinearGradientBrush(Color.FromRgb(8, 22, 43), Color.FromRgb(18, 64, 96), 25),
            BorderBrush = Hex("#E5B95C66"),
            BorderThickness = new Thickness(0, 0, 0, 1.5)
        };
        var hDock = new DockPanel();
        var logoImg = LoadEmbeddedLogo();
        if (logoImg is not null)
        {
            var img = new Image { Source = logoImg, Width = 58, Height = 58, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(img, Dock.Left);
            hDock.Children.Add(img);
        }
        var hStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        hStack.Children.Add(new TextBlock { Text = "INSTALLATION NATIVE WINDOWS DESKTOP · 100% BUREAU", Foreground = Hex("#E5B95C"), FontSize = 10.5, FontWeight = FontWeights.Bold });
        hStack.Children.Add(new TextBlock { Text = "NextStar Constellation™ Desktop", Foreground = Brushes.White, FontSize = 23, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(0, 2, 0, 3) });
        hStack.Children.Add(new TextBlock { Text = "Gestion de carrière footballistique · Vraies photos & Cartes FIFA · Détection vidéo IA · Réseau Social", Foreground = Hex("#A9CBE0"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
        hDock.Children.Add(hStack);
        header.Child = hDock;
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        // Footer Bar
        var footer = new Border
        {
            Padding = new Thickness(26, 14, 26, 14),
            Background = Hex("#081527"),
            BorderBrush = Hex("#1C385B"),
            BorderThickness = new Thickness(0, 1, 0, 0)
        };
        var fDock = new DockPanel();
        var btnWrap = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancelBtn = StyledButton("Fermer", isGold: false);
        cancelBtn.Margin = new Thickness(0, 0, 10, 0);
        cancelBtn.Click += (_, _) => Close();

        installBtn = StyledButton("⚡ Installer NextStar Desktop", isGold: true);
        installBtn.Click += OnInstallClicked;
        btnWrap.Children.Add(cancelBtn);
        btnWrap.Children.Add(installBtn);
        DockPanel.SetDock(btnWrap, Dock.Right);
        fDock.Children.Add(btnWrap);
        fDock.Children.Add(new TextBlock { Text = "v3.0 · Eco-CPU · SQLite Local · Sans serveur web", Foreground = Hex("#7EA1BC"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        footer.Child = fDock;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        // Center Form
        var body = new StackPanel { Margin = new Thickness(26, 20, 26, 16) };
        body.Children.Add(new TextBlock { Text = "DOSSIER D'INSTALLATION SUR CET ORDINATEUR", Foreground = Hex("#8BA8C0"), FontSize = 10.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });

        var dirRow = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var browseBtn = StyledButton("Parcourir…", isGold: false);
        browseBtn.Margin = new Thickness(10, 0, 0, 0);
        dirBox = new TextBox
        {
            Text = defaultDir,
            Padding = new Thickness(11, 8, 11, 8),
            FontSize = 12.5,
            Background = Hex("#0F223D"),
            Foreground = Brushes.White,
            BorderBrush = Hex("#1F4168"),
            BorderThickness = new Thickness(1)
        };
        browseBtn.Click += (_, _) =>
        {
            var dlg = new OpenFolderDialog { Title = "Choisir le dossier d'installation NextStar Desktop" };
            if (dlg.ShowDialog(this) == true) dirBox.Text = Path.Combine(dlg.FolderName, "NextStar");
        };
        DockPanel.SetDock(browseBtn, Dock.Right);
        dirRow.Children.Add(browseBtn);
        dirRow.Children.Add(dirBox);
        body.Children.Add(dirRow);

        // Options Card
        var optsCard = new Border
        {
            Background = Hex("#0C1B31"),
            BorderBrush = Hex("#1C385B"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 18)
        };
        var optsStack = new StackPanel();
        chkDesktop = MakeCheck("Créer une icône de lancement sur le Bureau Windows", true);
        chkStartMenu = MakeCheck("Ajouter NextStar Constellation Desktop au Menu Démarrer", true);
        chkLaunch = MakeCheck("Lancer l'application immédiatement après l'installation", true);
        optsStack.Children.Add(chkDesktop);
        optsStack.Children.Add(chkStartMenu);
        optsStack.Children.Add(chkLaunch);
        optsCard.Child = optsStack;
        body.Children.Add(optsCard);

        // Progress Section
        statusLabel = new TextBlock
        {
            Text = "Prêt à installer l'application de bureau NextStar Constellation Desktop.",
            Foreground = Hex("#D7E6F4"),
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 8)
        };
        progressBar = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Height = 12,
            Background = Hex("#0F223D"),
            Foreground = Hex("#E5B95C"),
            BorderBrush = Hex("#1F4168")
        };
        body.Children.Add(statusLabel);
        body.Children.Add(progressBar);

        root.Children.Add(body);
        Content = root;
    }

    private async void OnInstallClicked(object sender, RoutedEventArgs e)
    {
        var installDir = dirBox.Text.Trim();
        if (installFinished)
        {
            var exe = Path.Combine(installDir, SetupProgram.MainExeName);
            if (File.Exists(exe))
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = installDir, UseShellExecute = true });
            Close();
            return;
        }

        if (string.IsNullOrWhiteSpace(installDir))
        {
            MessageBox.Show("Veuillez choisir un dossier d'installation valide.", "NextStar Setup", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        installBtn.IsEnabled = false;
        dirBox.IsEnabled = false;
        var prog = new Progress<(int Pct, string Status)>(p =>
        {
            progressBar.Value = p.Pct;
            statusLabel.Text = p.Status;
        });

        try
        {
            await SetupProgram.InstallPayloadAsync(
                installDir,
                chkDesktop.IsChecked == true,
                chkStartMenu.IsChecked == true,
                registerUninstall: true,
                prog);

            installFinished = true;
            progressBar.Foreground = Hex("#22C55E");
            installBtn.Content = "🚀 Lancer NextStar Desktop";
            installBtn.IsEnabled = true;

            if (chkLaunch.IsChecked == true)
            {
                var exe = Path.Combine(installDir, SetupProgram.MainExeName);
                if (File.Exists(exe))
                    Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = installDir, UseShellExecute = true });
                Close();
            }
        }
        catch (Exception ex)
        {
            statusLabel.Text = "Erreur : " + ex.Message;
            installBtn.IsEnabled = true;
            dirBox.IsEnabled = true;
            MessageBox.Show(ex.Message, "Erreur d'installation", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static CheckBox MakeCheck(string text, bool isChecked) => new()
    {
        Content = text,
        IsChecked = isChecked,
        Foreground = Hex("#E5F0FA"),
        FontSize = 12.5,
        Margin = new Thickness(0, 4, 0, 6)
    };

    private static Button StyledButton(string text, bool isGold)
    {
        var btn = new Button
        {
            Content = text,
            Padding = new Thickness(16, 9, 16, 9),
            FontWeight = FontWeights.Bold,
            FontSize = 12.5,
            Cursor = System.Windows.Input.Cursors.Hand,
            Background = isGold ? Hex("#E5B95C") : Hex("#132948"),
            Foreground = isGold ? Hex("#081527") : Brushes.White,
            BorderBrush = isGold ? Hex("#E5B95C") : Hex("#254A75"),
            BorderThickness = new Thickness(1),
            Effect = isGold ? new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black } : null
        };
        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        tpl.VisualTree = bd;
        btn.Template = tpl;
        return btn;
    }

    private static BitmapImage? LoadEmbeddedLogo()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NextStar.Logo.png");
            if (stream is null) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = stream;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private static SolidColorBrush Hex(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }
}
