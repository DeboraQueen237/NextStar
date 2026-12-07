using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using NextStar.Desktop.Controls;
using NextStar.Desktop.Services;
using NextStar.Desktop.Views;
using NextStar.Infrastructure.Services;
using V = NextStar.Desktop.Controls.VisualControlsFactory;

namespace NextStar.Desktop;

public sealed class MainWindow : Window
{
    private readonly NextStarDesktopRepository repo;
    private readonly DesktopAppState state;
    private readonly Grid rootOverlayGrid = new();
    private readonly DockPanel frame = new();
    private readonly StackPanel navigation = new();
    private readonly ContentControl pageHost = new();
    private readonly TextBlock statusText = new();
    private readonly TextBlock topTitleText = new();
    private readonly TextBlock topSubText = new();
    private readonly TextBlock workspaceHeaderText = new();
    private readonly TextBlock workspaceValueText = new();
    private readonly TextBlock profileNameText = new();
    private readonly TextBlock profileRoleText = new();
    private Button? themeBtn;
    private Button? langBtn;
    private Button? alertsBtn;
    private TextBox? quickSearchBox;

    // Lightweight one-shot Toast Notification Overlay (0% idle CPU)
    private readonly Border toastBanner;
    private readonly TextBlock toastTitle = new() { FontWeight = FontWeights.ExtraBold, FontSize = 12.5, Foreground = Brushes.White };
    private readonly TextBlock toastMsg = new() { FontSize = 11.5, Foreground = V.Hex("#C5E1F2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
    private readonly DispatcherTimer toastTimer;

    private static readonly (string Route, string LabelFr, string LabelEn, string Icon)[] NavigationItems =
    [
        ("dashboard", "Vue d’ensemble", "Overview", "⌂"),
        ("players", "Joueurs & Carrières", "Players & Careers", "♟"),
        ("scouting", "Observations Scout", "Scout Mode", "◎"),
        ("comparison", "Comparaison", "Head-to-Head", "⇄"),
        ("analytics", "Statistiques", "Analytics", "▤"),
        ("arena", "Arena Tactique & FIFA", "Tactical Arena & FIFA", "⚽"),
        ("vision", "Détection Vidéo IA", "Vision AI Scouting", "◉"),
        ("videos", "NextStar TV · Vidéos", "NextStar TV · Videos", "▷"),
        ("social", "Réseau Social & Club", "Social Hub & Club", "◌"),
        ("reports", "Rapports PDF & Excel", "PDF & Excel Reports", "▧"),
        ("settings", "Paramètres & Thème", "Settings & Theme", "⚙")
    ];

    public MainWindow()
    {
        repo = App.Repo;
        state = App.State;
        Title = "NextStar Constellation · Gestion de Carrière Footballistique & Détection de Talents IA";
        Width = 1520;
        Height = 960;
        MinWidth = 1120;
        MinHeight = 720;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SetResourceReference(BackgroundProperty, "BgWindow");

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "nextstar.ico");
        var iconBmp = V.LoadBitmapSafe(iconPath, 64);
        if (iconBmp is not null) Icon = iconBmp;

        toastBanner = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 28, 44),
            MaxWidth = 360,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 12, 16, 12),
            Background = V.Hex("#091C34"),
            BorderBrush = V.Hex("#E5B95C"),
            BorderThickness = new Thickness(1.5),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black },
            Child = new StackPanel { Children = { toastTitle, toastMsg } }
        };

        toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.8) };
        toastTimer.Tick += (_, _) =>
        {
            toastTimer.Stop();
            toastBanner.Visibility = Visibility.Collapsed;
        };

        rootOverlayGrid.Children.Add(frame);
        rootOverlayGrid.Children.Add(toastBanner);
        Content = rootOverlayGrid;

        BuildShell();
        state.StateChanged += Render;
        state.ToastRequested += OnToastRequested;
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            toastTimer.Stop();
            state.StateChanged -= Render;
            state.ToastRequested -= OnToastRequested;
        };
        Render();
    }

    private void OnToastRequested(string title, string message, string tone)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => OnToastRequested(title, message, tone));
            return;
        }

        toastTitle.Text = title;
        toastMsg.Text = message;
        toastBanner.BorderBrush = tone switch
        {
            "warning" or "error" => V.Hex("#F87171"),
            "info" => V.Hex("#22B8CF"),
            _ => V.Hex("#E5B95C")
        };
        toastBanner.Visibility = Visibility.Visible;
        toastTimer.Stop();
        toastTimer.Start();
    }

    private void BuildShell()
    {
        var sidebar = new Border
        {
            Width = 254,
            Padding = new Thickness(16, 20, 14, 16),
            BorderThickness = new Thickness(0, 0, 1, 0)
        };
        sidebar.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
        sidebar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        DockPanel.SetDock(sidebar, Dock.Left);

        var sidebarContent = new DockPanel();

        // Brand Logo + Wordmark
        var brandRow = new DockPanel { Margin = new Thickness(4, 0, 0, 22), Cursor = Cursors.Hand };
        brandRow.MouseLeftButtonUp += (_, _) => state.Navigate("dashboard");
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "logo_clean.png");
        var logoBmp = V.LoadBitmapSafe(logoPath, 96);
        if (logoBmp is not null)
        {
            var logoImg = new Image { Source = logoBmp, Width = 38, Height = 38, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(logoImg, Dock.Left);
            brandRow.Children.Add(logoImg);
        }
        var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandText.Children.Add(new TextBlock { Text = "NEXTSTAR", Foreground = V.Hex("#F3F8FD"), FontSize = 20, FontWeight = FontWeights.ExtraBold });
        brandText.Children.Add(new TextBlock { Text = "CONSTELLATION DESKTOP", Foreground = V.Hex("#E5B95C"), FontSize = 9, FontWeight = FontWeights.Bold });
        brandRow.Children.Add(brandText);
        DockPanel.SetDock(brandRow, Dock.Top);
        sidebarContent.Children.Add(brandRow);

        // Workspace Badge
        var workspace = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(11, 9, 10, 9), Background = V.Hex("#10233B"), BorderBrush = V.Hex("#1E3C61"), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 16) };
        var workspaceStack = new StackPanel();
        workspaceHeaderText.Foreground = V.Hex("#8BA8C0");
        workspaceHeaderText.FontSize = 9;
        workspaceHeaderText.FontWeight = FontWeights.Bold;
        workspaceValueText.Foreground = Brushes.White;
        workspaceValueText.FontSize = 12;
        workspaceValueText.FontWeight = FontWeights.SemiBold;
        workspaceValueText.Margin = new Thickness(0, 3, 0, 0);
        workspaceValueText.TextTrimming = TextTrimming.CharacterEllipsis;
        workspaceStack.Children.Add(workspaceHeaderText);
        workspaceStack.Children.Add(workspaceValueText);
        workspace.Child = workspaceStack;
        DockPanel.SetDock(workspace, Dock.Top);
        sidebarContent.Children.Add(workspace);

        // Profile & Quick Role Switcher at bottom
        var profile = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(11),
            Background = V.Hex("#10233B"),
            BorderBrush = V.Hex("#1E3C61"),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 12, 0, 0),
            VerticalAlignment = VerticalAlignment.Bottom,
            Cursor = Cursors.Hand,
            ToolTip = "Cliquer pour changer de rôle (Admin / Scout / Coach / Viewer)"
        };
        var profileText = new StackPanel();
        profileNameText.Foreground = Brushes.White;
        profileNameText.FontWeight = FontWeights.Bold;
        profileNameText.FontSize = 12;
        profileRoleText.Foreground = V.Hex("#E5B95C");
        profileRoleText.FontSize = 10.5;
        profileRoleText.Margin = new Thickness(0, 2, 0, 0);
        profileText.Children.Add(profileNameText);
        profileText.Children.Add(profileRoleText);
        profile.Child = profileText;
        profile.MouseLeftButtonUp += (_, _) =>
        {
            var nextRole = state.UserRole switch
            {
                "Admin" => "Recruiter",
                "Recruiter" => "Coach",
                "Coach" => "ReadOnly",
                _ => "Admin"
            };
            state.SetRole(state.UserName, nextRole);
        };
        DockPanel.SetDock(profile, Dock.Bottom);
        sidebarContent.Children.Add(profile);

        navigation.Orientation = Orientation.Vertical;
        sidebarContent.Children.Add(new ScrollViewer { Content = navigation, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        sidebar.Child = sidebarContent;
        frame.Children.Add(sidebar);

        // Main Right Shell
        var shell = new DockPanel();
        var topBar = new Border { Padding = new Thickness(24, 11, 24, 11), BorderThickness = new Thickness(0, 0, 0, 1) };
        topBar.SetResourceReference(Border.BackgroundProperty, "BgTopbar");
        topBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

        var bar = new DockPanel();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

        quickSearchBox = V.StyledInput("", "Rechercher un joueur, club...");
        quickSearchBox.Width = 215;
        quickSearchBox.Margin = new Thickness(0, 0, 8, 0);
        quickSearchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(quickSearchBox.Text))
                CoreViews.ApplyGlobalPlayerSearch(quickSearchBox.Text, state);
        };
        actions.Children.Add(quickSearchBox);

        alertsBtn = V.ActionButton("🔔 0", "outline", (_, _) => OpenAlertsModal());
        langBtn = V.ActionButton("🌐 FR / EN", "outline", (_, _) => state.ToggleLanguage());
        themeBtn = V.ActionButton("☼ Clair", "outline", (_, _) => state.ToggleTheme(System.Windows.Application.Current.Resources));
        actions.Children.Add(alertsBtn);
        actions.Children.Add(langBtn);
        actions.Children.Add(themeBtn);
        DockPanel.SetDock(actions, Dock.Right);
        bar.Children.Add(actions);

        var titleBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        topTitleText.FontSize = 14.5;
        topTitleText.FontWeight = FontWeights.ExtraBold;
        topTitleText.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        topSubText.FontSize = 10.5;
        topSubText.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        titleBlock.Children.Add(topTitleText);
        titleBlock.Children.Add(topSubText);
        bar.Children.Add(titleBlock);
        topBar.Child = bar;
        DockPanel.SetDock(topBar, Dock.Top);
        shell.Children.Add(topBar);

        var statusBar = new Border { Padding = new Thickness(20, 6, 20, 6), BorderThickness = new Thickness(0, 1, 0, 0) };
        statusBar.SetResourceReference(Border.BackgroundProperty, "BgTopbar");
        statusBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

        var statusDock = new DockPanel();
        var ecoBadge = new TextBlock { Text = "🌡 Eco-CPU Actif · 100% Native Windows Desktop", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22C55E") };
        DockPanel.SetDock(ecoBadge, Dock.Right);
        statusDock.Children.Add(ecoBadge);

        statusText.FontSize = 10.5;
        statusText.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        statusText.Text = $"SQLite Desktop · {Path.GetFileName(repo.DatabasePath)}";
        statusDock.Children.Add(statusText);
        statusBar.Child = statusDock;
        DockPanel.SetDock(statusBar, Dock.Bottom);
        shell.Children.Add(statusBar);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroll.Content = pageHost;
        shell.Children.Add(scroll);
        frame.Children.Add(shell);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        statusText.Text = state.T("Synchronisation de l’actualité football en direct…", "Syncing live football news…");
        var count = await repo.SyncLiveFootballNewsAsync();
        statusText.Text = count > 0
            ? $"SQLite Desktop ({Path.GetFileName(repo.DatabasePath)}) · +{count} {state.T("articles BBC Sport synchronisés", "BBC Sport articles synced")} · {DateTime.Now:HH:mm}"
            : $"SQLite Desktop ({Path.GetFileName(repo.DatabasePath)}) · {state.T("Base locale prête & actualité à jour", "Local DB ready & news up to date")}";
        if (state.ActiveRoute is "dashboard" or "social") Render();
    }

    private void OpenAlertsModal()
    {
        var alerts = repo.GetAlerts();
        var win = CoreViews.CreateModalWindow(state, "🔔 " + state.T("Centre d'Alertes & Signaux", "Alerts & Scouting Signals"), 520, 480);
        var sp = new StackPanel { Margin = new Thickness(20) };
        sp.Children.Add(V.ActionButton("✓ " + state.T("Tout marquer comme lu", "Mark All as Read"), "primary", (_, _) =>
        {
            repo.MarkAllAlertsRead();
            win.Close();
            Render();
        }).Also(b => b.Margin = new Thickness(0, 0, 0, 12)));

        foreach (var al in alerts)
        {
            var item = al;
            var card = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 8),
                BorderThickness = new Thickness(3, 0, 0, 0),
                BorderBrush = V.Hex(item.Severity == "Urgent" ? "#F87171" : "#E5B95C"),
                Cursor = item.PlayerId.HasValue ? Cursors.Hand : Cursors.Arrow
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = $"{item.PlayerName} · {item.Type}", FontWeight = FontWeights.Bold, FontSize = 12 }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            body.Children.Add(new TextBlock { Text = state.IsEn ? item.MessageEn : item.MessageFr, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary")));
            card.Child = body;
            if (item.PlayerId.HasValue)
            {
                var pid = item.PlayerId.Value;
                card.MouseLeftButtonUp += (_, _) => { win.Close(); state.Navigate("player_detail", pid); };
            }
            sp.Children.Add(card);
        }
        win.Content = new ScrollViewer { Content = sp };
        win.ShowDialog();
    }

    private void Render()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(Render);
            return;
        }

        workspaceHeaderText.Text = state.T("ESPACE ACTIF", "ACTIVE WORKSPACE");
        workspaceValueText.Text = state.Workspace;
        profileNameText.Text = $"👑 {state.UserName}";
        profileRoleText.Text = $"{state.RoleLabel(state.UserRole)} ↻";

        topTitleText.Text = "NextStar Constellation™ Desktop";
        topSubText.Text = state.T(
            "Gestion de carrière · Cartes FIFA & Vraies Photos · Vision AI™ · Réseau Social",
            "Career Management · Real-Photo FIFA Cards · Vision AI™ · Football Social Hub");

        if (langBtn is not null) langBtn.Content = state.IsEn ? "🇬🇧 EN → FR" : "🇫🇷 FR → EN";
        if (themeBtn is not null) themeBtn.Content = state.IsDark ? "☼ " + state.T("Clair", "Light") : "☾ " + state.T("Sombre", "Dark");
        if (alertsBtn is not null)
        {
            var unread = repo.GetAlerts().Count(a => !a.IsRead);
            alertsBtn.Content = $"🔔 {unread}";
        }
        if (quickSearchBox is not null)
            quickSearchBox.ToolTip = state.T("Tapez un nom ou un club puis Entrée", "Type a player or club name and press Enter");

        navigation.Children.Clear();
        foreach (var item in NavigationItems)
        {
            var active = state.ActiveRoute == item.Route || (item.Route == "players" && state.ActiveRoute == "player_detail");
            var label = state.T(item.LabelFr, item.LabelEn);
            var button = new Button
            {
                Content = $"{item.Icon}    {label}",
                Tag = item.Route,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(12, 9.5, 8, 9.5),
                Margin = new Thickness(0, 2, 0, 2),
                BorderThickness = new Thickness(active ? 3 : 0, 0, 0, 0),
                BorderBrush = active ? V.Hex("#E5B95C") : Brushes.Transparent,
                FontSize = 12,
                FontWeight = active ? FontWeights.Bold : FontWeights.Medium,
                Foreground = active ? Brushes.White : V.Hex("#9EB5C9"),
                Background = active ? V.Hex("#154563") : Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            button.Click += (_, _) => state.Navigate(item.Route);
            navigation.Children.Add(button);
        }

        pageHost.Content = state.ActiveRoute switch
        {
            "dashboard" => CoreViews.BuildDashboard(repo, state, Render),
            "players" => CoreViews.BuildPlayers(repo, state, Render),
            "player_detail" => CoreViews.BuildPlayerDetail(repo, state, Render),
            "scouting" => CoreViews.BuildScouting(repo, state, Render),
            "comparison" => CoreViews.BuildComparison(repo, state, Render),
            "analytics" => CoreViews.BuildAnalytics(repo, state),
            "arena" => new ArenaDesktopView(repo, state),
            "vision" => new VisionDesktopView(repo, state, Render),
            "videos" => SocialDesktopViews.BuildVideos(repo, state, Render),
            "social" => SocialDesktopViews.BuildSocial(repo, state, Render),
            "reports" => CoreViews.BuildReports(repo, state),
            "settings" => CoreViews.BuildSettings(repo, state, Render),
            _ => CoreViews.BuildDashboard(repo, state, Render)
        };
        pageHost.Margin = new Thickness(26, 22, 26, 26);
    }
}

internal static class FrameworkElementExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
