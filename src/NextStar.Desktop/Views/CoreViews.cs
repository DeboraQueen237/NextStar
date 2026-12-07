using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NextStar.Desktop.Controls;
using NextStar.Desktop.Services;
using NextStar.Domain;
using NextStar.Infrastructure.Services;
using NextStar.Shared;
using V = NextStar.Desktop.Controls.VisualControlsFactory;

namespace NextStar.Desktop.Views;

public static class CoreViews
{
    private static void OpenFileWithShell(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
    }

    private static FrameworkElement PageHeader(DesktopAppState state, string eyebrow, string title, string subtitle, params UIElement[] actions)
    {
        var dock = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
        var actWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var a in actions) actWrap.Children.Add(a);
        DockPanel.SetDock(actWrap, Dock.Right);
        dock.Children.Add(actWrap);

        var left = new StackPanel();
        var eb = new TextBlock { Text = eyebrow.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") };
        var h1 = new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(0, 3, 0, 3) };
        h1.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        var sub = new TextBlock { Text = subtitle, FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        left.Children.Add(eb); left.Children.Add(h1); left.Children.Add(sub);
        dock.Children.Add(left);
        return dock;
    }

    // =========================================================================
    // 1. DASHBOARD VIEW
    // =========================================================================
    public static FrameworkElement BuildDashboard(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var dash = repo.GetDashboard();
        var root = new StackPanel();

        var dateStr = DateTime.Now.ToString("dddd d MMMM yyyy", new CultureInfo(state.IsEn ? "en-US" : "fr-FR"));
        root.Children.Add(PageHeader(state,
            $"{dateStr} · {state.T("Bonjour", "Welcome")} {state.UserName}",
            state.T("Constellation Football Desktop", "Football Constellation Desktop"),
            state.T("Gestion des joueurs et des carrières, scouting vidéo local, actualité sourcée et espace de travail du club.",
                    "Player and career management, local video scouting, sourced football news, and a club workspace."),
            V.ActionButton("🎯 " + state.T("Analyser une vidéo IA", "AI Video Scout"), "gold", (_, _) => state.Navigate("vision")),
            V.ActionButton("🌐 " + state.T("Réseau Social", "Social Hub"), "outline", (_, _) => state.Navigate("social")),
            V.ActionButton("＋ " + state.T("Nouveau joueur", "New Player"), "primary", (_, _) => OpenCreatePlayerDialog(repo, state, refresh))));

        // KPI 4-Column Row
        var kpiGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 18) };
        kpiGrid.Children.Add(KpiCard(state, state.T("Effectif & Stars Réelles", "Squad & Real Stars"), dash.PlayerCount.ToString(), "★ " + state.T("Photos officielles & Cartes FIFA", "Official portraits & FIFA Cards"), "#22B8CF", () => state.Navigate("players")));
        kpiGrid.Children.Add(KpiCard(state, state.T("StarScore™ moyen", "Average StarScore™"), dash.AverageScore > 0 ? dash.AverageScore.ToString("0.0") : "—", state.T("Constellation 5 piliers active", "5-Pillar Constellation active"), "#E5B95C", () => state.Navigate("analytics")));
        kpiGrid.Children.Add(KpiCard(state, state.T("Réseau & NextStar TV", "Social & NextStar TV"), $"{repo.GetSocialPosts().Count} / {repo.GetVideoClips().Count}", "🎬 " + state.T("Publications / Vidéos d'action", "Social posts / Action clips"), "#22C55E", () => state.Navigate("videos")));
        kpiGrid.Children.Add(KpiCard(state, state.T("Alertes & Détections IA", "Alerts & AI Detections"), dash.Alerts.ToString(), $"! {dash.UrgentAlerts} " + state.T("urgentes · Vision AI™ prêt", "urgent · Vision AI™ ready"), "#F87171", () => state.Navigate("vision")));
        root.Children.Add(kpiGrid);

        // Featured Real-Photo FIFA StarCards™
        var starSection = new StackPanel();
        var sh = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var seeAll = V.ActionButton(state.T("Voir les 18+ joueurs →", "Browse all players →"), "outline", (_, _) => state.Navigate("players"));
        DockPanel.SetDock(seeAll, Dock.Right);
        sh.Children.Add(seeAll);
        var stTitle = new StackPanel();
        var t1 = new TextBlock { Text = "✦ " + state.T("Joueurs suivis · Profils Constellation", "Tracked players · Constellation profiles"), FontSize = 16, FontWeight = FontWeights.Bold };
        t1.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        var t2 = new TextBlock { Text = state.T("Cliquez sur une carte pour ouvrir son dossier Constellation, son étoile 5 piliers et sa carrière.", "Click any card to open their Constellation dossier, 5-pillar star, and career timeline."), FontSize = 11.5 };
        t2.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        stTitle.Children.Add(t1); stTitle.Children.Add(t2);
        sh.Children.Add(stTitle);
        starSection.Children.Add(sh);

        var wrap = new WrapPanel();
        foreach (var p in dash.FeaturedPlayers)
            wrap.Children.Add(V.CreateFifaStarCard(p, state, id => state.Navigate("player_detail", id), 236));
        starSection.Children.Add(wrap);
        root.Children.Add(V.Card(state, starSection));

        // Bottom 2-column split: Quick Vision AI Banner + Latest Real News & Signals
        var bottomGrid = new Grid();
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Left: Vision AI + Pulse Chart
        var leftStack = new StackPanel();
        var visionBanner = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18),
            Margin = new Thickness(0, 0, 0, 14),
            Background = new LinearGradientBrush(Color.FromRgb(11, 31, 58), Color.FromRgb(22, 82, 108), 25),
            BorderBrush = V.Hex("#E5B95C"),
            BorderThickness = new Thickness(1.5)
        };
        var vbStack = new StackPanel();
        vbStack.Children.Add(new TextBlock { Text = "🎯 NEXTSTAR VISION · " + state.T("ANALYSE VIDÉO LOCALE", "LOCAL VIDEO ANALYSIS"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = V.Hex("#E5B95C") });
        vbStack.Children.Add(new TextBlock { Text = state.T("Chargez la vidéo d'un jeune talent en match ou en démonstration", "Upload any youth talent match or skills video"), FontSize = 17, FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White, Margin = new Thickness(0, 5, 0, 4) });
        vbStack.Children.Add(new TextBlock { Text = state.T("Analysez le mouvement visible image par image, enregistrez un rapport et ouvrez un suivi carrière pour le joueur.", "Measure visible movement frame by frame, save a report, and create a career record for the player."), FontSize = 12, Foreground = V.Hex("#BBD9E6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
        vbStack.Children.Add(V.ActionButton("🚀 " + state.T("Ouvrir NextStar Vision AI™", "Launch NextStar Vision AI™"), "gold", (_, _) => state.Navigate("vision")));
        visionBanner.Child = vbStack;
        leftStack.Children.Add(visionBanner);

        // Weekly Pulse bars
        var pulsePanel = new StackPanel();
        var pHead = new TextBlock { Text = state.T("Activité scouting · 7 dernières semaines", "Scouting activity · last 7 weeks"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
        pHead.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        pulsePanel.Children.Add(pHead);
        var barsGrid = new UniformGrid { Columns = dash.WeeklyPulseSeries.Count, Height = 125 };
        for (int i = 0; i < dash.WeeklyPulseSeries.Count; i++)
        {
            var val = dash.WeeklyPulseSeries[i];
            var colStack = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6, 0, 6, 0) };
            colStack.Children.Add(new TextBlock { Text = val.ToString("0.0"), FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Foreground = V.Hex("#84A3BD") });
            colStack.Children.Add(new Border
            {
                Height = Math.Clamp((val - 72) * 6.5, 22, 95),
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Background = i == dash.WeeklyPulseSeries.Count - 1 ? V.Hex("#E5B95C") : V.Hex("#22B8CF")
            });
            barsGrid.Children.Add(colStack);
        }
        pulsePanel.Children.Add(barsGrid);
        leftStack.Children.Add(V.Card(state, pulsePanel));
        Grid.SetColumn(leftStack, 0);
        bottomGrid.Children.Add(leftStack);

        // Right: Signals & Real 2026 Highlights
        var rightStack = new StackPanel();
        var rTitle = new TextBlock { Text = "📰 " + state.T("Actualité football · BBC Sport", "Football news · BBC Sport"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        rTitle.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        rightStack.Children.Add(rTitle);

        var latestNews = repo.GetSocialPosts(SocialChannel.News).Where(post => !string.IsNullOrWhiteSpace(post.SourceUrl)).Take(4).ToList();
        if (latestNews.Count == 0)
        {
            var emptyNews = new TextBlock { Text = state.T("Les articles apparaîtront après l’actualisation du flux.", "Articles appear after the news feed refreshes."), FontSize = 11, TextWrapping = TextWrapping.Wrap };
            emptyNews.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            rightStack.Children.Add(emptyNews);
        }
        foreach (var news in latestNews)
        {
            var row = new StackPanel { Margin = new Thickness(0, 7, 0, 7) };
            var title = new TextBlock { Text = news.ContentFr.Split("\n\n")[0], FontWeight = FontWeights.Bold, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
            title.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            row.Children.Add(title);
            var sourceDate = new TextBlock { Text = $"{news.SourceName} · {(news.SourcePublishedAt ?? news.CreatedAt).ToLocalTime():dd MMM HH:mm}", FontSize = 9.5 };
            sourceDate.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            row.Children.Add(sourceDate);
            rightStack.Children.Add(row);
        }

        // Top U21 gems mini list
        var gemHdr = new TextBlock { Text = "💎 " + state.T("Pépites U22 à suivre", "U22 Wonderkids Watchlist"), FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 8), Foreground = V.Hex("#E5B95C") };
        rightStack.Children.Add(gemHdr);
        foreach (var gem in dash.HiddenGems.Take(3))
        {
            var gRow = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Cursor = Cursors.Hand };
            var portrait = V.CreatePlayerPortrait(gem.PhotoPath, gem.Avatar, 36);
            portrait.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(portrait, Dock.Left);
            var pill = V.Pill($"{gem.Score:0.0}", "gold");
            DockPanel.SetDock(pill, Dock.Right);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nm = new TextBlock { Text = gem.Name, FontWeight = FontWeights.Bold, FontSize = 12.5 };
            nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            var meta = new TextBlock { Text = $"{gem.Club} · {gem.Age} {state.T("ans", "yrs")}", FontSize = 10.5 };
            meta.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            info.Children.Add(nm); info.Children.Add(meta);
            gRow.Children.Add(portrait); gRow.Children.Add(pill); gRow.Children.Add(info);
            gRow.MouseLeftButtonUp += (_, _) => state.Navigate("player_detail", gem.Id);
            rightStack.Children.Add(gRow);
        }

        var rightCard = V.Card(state, rightStack);
        Grid.SetColumn(rightCard, 2);
        bottomGrid.Children.Add(rightCard);
        root.Children.Add(bottomGrid);

        return root;
    }

    private static Border KpiCard(DesktopAppState state, string label, string value, string sub, string accentHex, Action onClick)
    {
        var sp = new StackPanel();
        var l = new TextBlock { Text = label, FontSize = 11.5, FontWeight = FontWeights.SemiBold };
        l.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        var v = new TextBlock { Text = value, FontSize = 27, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex(accentHex), Margin = new Thickness(0, 6, 0, 3) };
        var s = new TextBlock { Text = sub, FontSize = 11 };
        s.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
        sp.Children.Add(l); sp.Children.Add(v); sp.Children.Add(s);

        var card = V.Card(state, sp, new Thickness(16), new Thickness(0, 0, 12, 0));
        card.Cursor = Cursors.Hand;
        card.MouseLeftButtonUp += (_, _) => onClick();
        return card;
    }

    // =========================================================================
    // 2. PLAYERS & FIFA CARDS ROSTER VIEW (CRUD + Photo + CSV/Excel + Trash)
    // =========================================================================
    private static string playersSearch = "";
    private static string playersPosFilter = "";
    private static string playersSort = "score_desc";
    private static string playersViewMode = "cards"; // cards, table, trash

    public static void ApplyGlobalPlayerSearch(string query, DesktopAppState state)
    {
        playersSearch = query.Trim();
        playersViewMode = "cards";
        state.Navigate("players");
    }

    public static FrameworkElement BuildPlayers(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var all = repo.SearchPlayers(includeDeleted: true);
        var active = all.Where(x => !x.IsDeleted).ToList();
        var archived = all.Where(x => x.IsDeleted).ToList();

        var root = new StackPanel();
        root.Children.Add(PageHeader(state,
            "NextStar Core · Player Roster",
            state.T("Joueurs, Carrières & Cartes FIFA", "Players, Careers & FIFA Cards"),
            state.T("Profils de footballeurs à vérifier, gestion de carrière, évaluations du club, import CSV et exports.",
                    "Footballer profiles to verify, career management, club ratings, CSV import, and exports."),
            V.ActionButton("⇧ " + state.T("Importer CSV", "Import CSV"), "outline", (_, _) => DoImportCsv(repo, state, refresh)),
            V.ActionButton("⇩ Excel (.xlsx)", "outline", (_, _) => DoExportExcel(repo, state, active)),
            V.ActionButton("⇩ CSV", "outline", (_, _) => DoExportCsv(repo, state, active)),
            V.ActionButton("＋ " + state.T("Nouveau joueur", "New Player"), "primary", (_, _) => OpenCreatePlayerDialog(repo, state, refresh))));

        // View Mode Tabs + Filters Bar
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        tabs.Children.Add(V.ActionButton("🃏 " + state.T("Cartes FIFA", "FIFA Cards") + $" ({active.Count})", playersViewMode == "cards" ? "primary" : "outline", (_, _) => { playersViewMode = "cards"; refresh(); }));
        tabs.Children.Add(V.ActionButton("▤ " + state.T("Tableau Pro", "Pro Table"), playersViewMode == "table" ? "primary" : "outline", (_, _) => { playersViewMode = "table"; refresh(); }));
        if (state.CanManageAdmin)
            tabs.Children.Add(V.ActionButton($"🗑 {state.T("Corbeille", "Trash")} ({archived.Count})", playersViewMode == "trash" ? "danger" : "outline", (_, _) => { playersViewMode = "trash"; refresh(); }));
        DockPanel.SetDock(tabs, Dock.Left);
        bar.Children.Add(tabs);

        var filterWrap = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var searchBox = V.StyledInput(playersSearch);
        searchBox.Width = 220; searchBox.Margin = new Thickness(0, 0, 8, 0);
        searchBox.ToolTip = state.T("Rechercher nom, club, pays, ADN...", "Search name, club, nation, DNA...");
        searchBox.KeyUp += (_, _) => { playersSearch = searchBox.Text; refresh(); };

        var posCombo = new ComboBox { Width = 155, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 6, 8, 6) };
        posCombo.Items.Add(new ComboBoxItem { Content = state.T("Tous les postes", "All positions"), Tag = "" });
        foreach (var pos in Enum.GetValues<PlayerPosition>())
            posCombo.Items.Add(new ComboBoxItem { Content = state.PosLabel(pos), Tag = pos.ToString() });
        posCombo.SelectedIndex = string.IsNullOrEmpty(playersPosFilter) ? 0 : Enum.GetValues<PlayerPosition>().ToList().FindIndex(p => p.ToString() == playersPosFilter) + 1;
        posCombo.SelectionChanged += (_, _) => { playersPosFilter = (posCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? ""; refresh(); };

        var sortCombo = new ComboBox { Width = 165, Padding = new Thickness(8, 6, 8, 6) };
        sortCombo.Items.Add(new ComboBoxItem { Content = state.T("StarScore décroissant", "StarScore High→Low"), Tag = "score_desc" });
        sortCombo.Items.Add(new ComboBoxItem { Content = state.T("Plus jeunes d'abord", "Youngest First"), Tag = "age_asc" });
        sortCombo.Items.Add(new ComboBoxItem { Content = state.T("Valeur marchande", "Market Value"), Tag = "value_desc" });
        sortCombo.Items.Add(new ComboBoxItem { Content = state.T("Nom A → Z", "Name A → Z"), Tag = "name_asc" });
        sortCombo.SelectedIndex = playersSort switch { "age_asc" => 1, "value_desc" => 2, "name_asc" => 3, _ => 0 };
        sortCombo.SelectionChanged += (_, _) => { playersSort = (sortCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "score_desc"; refresh(); };

        filterWrap.Children.Add(searchBox); filterWrap.Children.Add(posCombo); filterWrap.Children.Add(sortCombo);
        bar.Children.Add(filterWrap);
        root.Children.Add(bar);

        // Apply filters
        IEnumerable<PlayerCardDto> filtered = active;
        if (!string.IsNullOrWhiteSpace(playersSearch))
            filtered = filtered.Where(x => x.Name.Contains(playersSearch, StringComparison.OrdinalIgnoreCase) || x.Club.Contains(playersSearch, StringComparison.OrdinalIgnoreCase) || x.Nationality.Contains(playersSearch, StringComparison.OrdinalIgnoreCase) || x.DnaCode.Contains(playersSearch, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(playersPosFilter))
            filtered = filtered.Where(x => x.PositionEnum.ToString() == playersPosFilter);
        filtered = playersSort switch
        {
            "age_asc" => filtered.OrderBy(x => x.Age),
            "value_desc" => filtered.OrderByDescending(x => x.MarketValueEur),
            "name_asc" => filtered.OrderBy(x => x.Name),
            _ => filtered.OrderByDescending(x => x.Score)
        };
        var list = filtered.ToList();

        if (playersViewMode == "trash")
        {
            var trashStack = new StackPanel();
            if (archived.Count == 0)
            {
                var empty = new TextBlock { Text = state.T("La corbeille est vide.", "Trash is empty."), Padding = new Thickness(24), HorizontalAlignment = HorizontalAlignment.Center };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
                trashStack.Children.Add(empty);
            }
            else
            {
                foreach (var p in archived)
                {
                    var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
                    var restoreBtn = V.ActionButton("↺ " + state.T("Restaurer", "Restore"), "primary", (_, _) =>
                    {
                        repo.RestorePlayer(p.Id, state.UserName);
                        state.ShowToast(state.T("Restauré", "Restored"), p.Name);
                        refresh();
                    });
                    DockPanel.SetDock(restoreBtn, Dock.Right);
                    var portrait = V.CreatePlayerPortrait(p.PhotoPath, p.Avatar, 42);
                    portrait.Margin = new Thickness(0, 0, 12, 0);
                    DockPanel.SetDock(portrait, Dock.Left);
                    var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    var nm = new TextBlock { Text = p.Name, FontWeight = FontWeights.Bold };
                    nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
                    var ratingLabel = p.Evaluations > 0 ? $"OVR {p.Score:0.0}" : state.T("À évaluer", "Unrated");
                    var meta = new TextBlock { Text = $"{state.PosLabel(p.PositionEnum)} · {p.Club} · {ratingLabel}", FontSize = 11.5 };
                    meta.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
                    info.Children.Add(nm); info.Children.Add(meta);
                    row.Children.Add(restoreBtn); row.Children.Add(portrait); row.Children.Add(info);
                    trashStack.Children.Add(row);
                }
            }
            root.Children.Add(V.Card(state, trashStack));
        }
        else if (playersViewMode == "cards")
        {
            var wrap = new WrapPanel();
            foreach (var p in list)
                wrap.Children.Add(V.CreateFifaStarCard(p, state, id => state.Navigate("player_detail", id)));
            root.Children.Add(wrap);
        }
        else
        {
            var tableStack = new StackPanel();
            foreach (var p in list)
            {
                var rowBorder = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 10, 8, 10), Cursor = Cursors.Hand };
                rowBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });

                var pCell = new StackPanel { Orientation = Orientation.Horizontal };
                var img = V.CreatePlayerPortrait(p.PhotoPath, p.Avatar, 40);
                img.Margin = new Thickness(0, 0, 10, 0);
                var nStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var nm = new TextBlock { Text = p.Name, FontWeight = FontWeights.Bold, FontSize = 13 };
                nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
                var sub = new TextBlock { Text = $"{state.Flag(p.Nationality)} {p.Nationality} · {(p.BirthDateApproximate ? "≈" : "")}{p.Age} {state.T("ans", "yrs")}", FontSize = 11 };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
                nStack.Children.Add(nm); nStack.Children.Add(sub);
                pCell.Children.Add(img); pCell.Children.Add(nStack);
                Grid.SetColumn(pCell, 0); g.Children.Add(pCell);

                var posT = new TextBlock { Text = state.PosLabel(p.PositionEnum), VerticalAlignment = VerticalAlignment.Center };
                posT.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
                Grid.SetColumn(posT, 1); g.Children.Add(posT);

                var clubT = new TextBlock { Text = $"{p.Club}\n{p.League}", FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
                clubT.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
                Grid.SetColumn(clubT, 2); g.Children.Add(clubT);

                var valT = new TextBlock { Text = V.FormatEur(p.MarketValueEur), FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(valT, 3); g.Children.Add(valT);

                var scT = new TextBlock { Text = p.Evaluations > 0 ? p.Score.ToString("0.0") : "—", FontSize = 16, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#E5B95C"), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(scT, 4); g.Children.Add(scT);

                var stPill = V.Pill(state.StatusLabel(p.Status), p.Status == "Injured" ? "warning" : p.Status == "Unverified" ? "violet" : "green");
                Grid.SetColumn(stPill, 5); g.Children.Add(stPill);

                rowBorder.Child = g;
                rowBorder.MouseLeftButtonUp += (_, _) => state.Navigate("player_detail", p.Id);
                tableStack.Children.Add(rowBorder);
            }
            root.Children.Add(V.Card(state, tableStack));
        }

        return root;
    }

    // =========================================================================
    // 3. PLAYER CONSTELLATION DETAIL VIEW
    // =========================================================================
    public static FrameworkElement BuildPlayerDetail(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var id = state.SelectedPlayerId ?? repo.SearchPlayers().FirstOrDefault()?.Id ?? Guid.Empty;
        var detail = repo.GetPlayerDetail(id);
        if (detail is null) return new TextBlock { Text = state.T("Joueur introuvable.", "Player not found."), Padding = new Thickness(30) };

        var p = detail.Player;
        var s = detail.Score;
        var root = new StackPanel();

        root.Children.Add(PageHeader(state,
            p.Evaluations > 0 ? $"NextStar Constellation · {s.DnaCode} · {p.League}" : $"NextStar Constellation · {state.StatusLabel(p.Status)}",
            p.Name,
            string.IsNullOrWhiteSpace(p.RealHeadlineFr) ? $"{state.PosLabel(p.PositionEnum)} · {p.Club}" : (state.IsEn ? p.RealHeadlineEn : p.RealHeadlineFr),
            V.ActionButton("← " + state.T("Joueurs", "Players"), "outline", (_, _) => state.Navigate("players")),
            V.ActionButton("📄 PDF Constellation", "gold", (_, _) => ExportPlayerPdf(repo, state, detail)),
            V.ActionButton("★ " + state.T("Évaluer", "Evaluate"), "primary", (_, _) => OpenEvaluationDialog(repo, state, detail, refresh)),
            V.ActionButton("✎ " + state.T("Photo & Profil", "Photo & Edit"), "outline", (_, _) => OpenEditPlayerDialog(repo, state, detail, refresh)),
            V.ActionButton("🗑 " + state.T("Archiver", "Archive"), "danger", (_, _) =>
            {
                if (MessageBox.Show(state.T($"Archiver {p.Name} dans la corbeille ?", $"Archive {p.Name} to Trash?"), "NextStar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    repo.ArchivePlayer(p.Id, state.UserName);
                    state.ShowToast(state.T("Archivé", "Archived"), p.Name, "warning");
                    state.Navigate("players");
                }
            })));

        // Hero Constellation Banner (FIFA Real-Photo Card + Info + 5-Pillar StarScore™)
        var hero = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 18),
            Background = new LinearGradientBrush(Color.FromRgb(8, 22, 43), Color.FromRgb(18, 60, 92), 20),
            BorderBrush = V.Hex("#E5B95C66"),
            BorderThickness = new Thickness(1.5)
        };
        var hg = new Grid();
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var card = V.CreateFifaStarCard(p, state, null, 226);
        card.Margin = new Thickness(0, 0, 22, 0);
        Grid.SetColumn(card, 0); hg.Children.Add(card);

        var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        center.Children.Add(V.Pill(p.Evaluations > 0 ? $"✦ {state.ArchetypeLabel(s.Archetype)} · {s.DnaCode}" : state.T("Fiche joueur · à vérifier", "Player profile · verify details"), "gold"));
        center.Children.Add(new TextBlock { Text = p.Name, FontSize = 26, FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White, Margin = new Thickness(0, 8, 0, 4) });
        center.Children.Add(new TextBlock { Text = $"{state.Flag(p.Nationality)} {p.Nationality} · {state.PosLabel(p.PositionEnum)} · {p.Club} ({p.League})", FontSize = 13.5, Foreground = V.Hex("#A8CCE0") });
        center.Children.Add(new TextBlock { Text = $"{(p.BirthDateApproximate ? "≈" : "")}{p.Age} {state.T("ans", "yrs")} · {(p.HeightCm > 0 ? p.HeightCm.ToString() : "—")} cm · {(p.WeightKg > 0 ? p.WeightKg.ToString("0.#") : "—")} kg · {state.T("Pied", "Foot")} {p.PreferredFoot} · {V.FormatEur(p.MarketValueEur)}", FontSize = 12, Foreground = V.Hex("#88B2C8"), Margin = new Thickness(0, 4, 0, 10) });

        var statPills = new WrapPanel();
        void AddTag(string t, string tone) { var pl = V.Pill(t, tone); pl.Margin = new Thickness(0, 0, 8, 8); statPills.Children.Add(pl); }
        if (p.Evaluations > 0)
        {
            AddTag($"Base {s.BaseScore:0.0} | Âge {(s.AgeFactor >= 0 ? "+" : "")}{s.AgeFactor:0.0}", "teal");
            AddTag($"± {s.Uncertainty:0.0} ({s.Confidence})", "green");
            AddTag(p.Matches > 0 ? $"{p.Matches} M · {p.Goals} G · {p.Assists} A · ★ {p.MatchRating:0.0}" : state.T("Stats de match non renseignées", "Match stats not entered"), "violet");
            AddTag(s.ArchetypeRule, "gold");
        }
        else AddTag(state.T("Aucune évaluation enregistrée", "No scouting evaluation recorded"), "violet");
        center.Children.Add(statPills);

        var actionRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        actionRow.Children.Add(V.ActionButton("⇄ " + state.T("Comparer", "Compare"), "outline", (_, _) => state.Navigate("comparison", p.Id)));
        actionRow.Children.Add(V.ActionButton("＋ " + state.T("Étape Carrière", "Add Career"), "outline", (_, _) => OpenCareerDialog(repo, state, p.Id, refresh)));
        actionRow.Children.Add(V.ActionButton("🩹 " + state.T("Blessure", "Log Injury"), "outline", (_, _) => OpenInjuryDialog(repo, state, p.Id, refresh)));
        actionRow.Children.Add(V.ActionButton("🏆 " + state.T("Trophée", "Add Award"), "outline", (_, _) => OpenAwardDialog(repo, state, p.Id, refresh)));
        center.Children.Add(actionRow);
        Grid.SetColumn(center, 1); hg.Children.Add(center);

        var starBox = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (p.Evaluations > 0)
        {
            starBox.Children.Add(V.CreateFivePillarStarCanvas(s.Pillars, s.PotentialScore, state, 232));
            starBox.Children.Add(new TextBlock { Text = state.T("Étoile 5 Piliers StarScore™", "5-Pillar StarScore™"), Foreground = V.Hex("#9CC0D4"), FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center });
        }
        else starBox.Children.Add(V.Pill(state.T("Évaluation requise", "Evaluation required"), "violet"));
        Grid.SetColumn(starBox, 2); hg.Children.Add(starBox);
        hero.Child = hg;
        root.Children.Add(hero);

        // Two-Column Deep Breakdown: Waterfall + Career / Projections / Training / Similar
        var grid2 = new Grid();
        grid2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        grid2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.95, GridUnitType.Star) });

        // Left: Waterfall Breakdown + Training Plan
        var leftCol = new StackPanel();
        var wfStack = new StackPanel();
        var wfH = new TextBlock { Text = "📊 " + state.T("Décomposition Explicable (Waterfall)", "Explainable Score Breakdown"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        wfH.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        wfStack.Children.Add(wfH);
        if (p.Evaluations == 0)
        {
            var noRating = new TextBlock { Text = state.T("Ajoutez une observation chiffrée pour calculer le StarScore.", "Add a scouting rating to calculate StarScore."), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };
            noRating.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            wfStack.Children.Add(noRating);
        }
        else foreach (var b in s.Breakdown)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            var cLbl = new TextBlock { Text = $"{state.CriterionLabel(b.Criterion)} ({b.Weight:0}%)", FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            cLbl.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var pb = new ProgressBar { Value = b.Value, Maximum = 100, Height = 8, Margin = new Thickness(8, 0, 8, 0), Foreground = V.Hex(b.Value >= 85 ? "#E5B95C" : "#22B8CF") };
            pb.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
            var vLbl = new TextBlock { Text = $"{b.Value:0} (+{b.Contribution:0.0})", FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = V.Hex("#22B8CF") };
            Grid.SetColumn(cLbl, 0); Grid.SetColumn(pb, 1); Grid.SetColumn(vLbl, 2);
            row.Children.Add(cLbl); row.Children.Add(pb); row.Children.Add(vLbl);
            wfStack.Children.Add(row);
        }
        leftCol.Children.Add(V.Card(state, wfStack));

        // Training Plan
        var trStack = new StackPanel();
        var trH = new TextBlock { Text = "🏋 " + state.T("Plan d'Entraînement Personnalisé", "Tailored Training Plan"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        trH.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        trStack.Children.Add(trH);
        if (detail.TrainingPlan.Count == 0)
        {
            var noPlan = new TextBlock { Text = state.T("Le plan apparaîtra après une première évaluation.", "A training plan will appear after the first evaluation."), FontSize = 12, TextWrapping = TextWrapping.Wrap };
            noPlan.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            trStack.Children.Add(noPlan);
        }
        foreach (var drill in detail.TrainingPlan)
        {
            var db = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(11), Margin = new Thickness(0, 0, 0, 8), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = V.Hex("#22B8CF") };
            db.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            var ds = new StackPanel();
            var dt = new TextBlock { Text = $"{(state.IsEn ? drill.TitleEn : drill.TitleFr)}  (+{drill.PotentialGain:0.0} pts)", FontWeight = FontWeights.Bold, FontSize = 12.5 };
            dt.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            var dd = new TextBlock { Text = state.IsEn ? drill.DescriptionEn : drill.DescriptionFr, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            dd.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            ds.Children.Add(dt); ds.Children.Add(dd);
            db.Child = ds;
            trStack.Children.Add(db);
        }
        leftCol.Children.Add(V.Card(state, trStack));
        Grid.SetColumn(leftCol, 0); grid2.Children.Add(leftCol);

        // Right: Projections + Living Timeline + Similar Players
        var rightCol = new StackPanel();
        var prStack = new StackPanel();
        var prH = new TextBlock { Text = $"📈 {state.T("Projections 6 & 12 mois", "6 & 12 Month Projections")} (Pulse: {detail.PulseSlope?.ToString("+0.0;-0.0") ?? "N/A"})", FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        prH.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        prStack.Children.Add(prH);
        if (detail.Projections.Count == 0)
        {
            var noProjection = new TextBlock { Text = state.T("Projections masquées jusqu’à l’ajout d’une évaluation.", "Projections are hidden until an evaluation is added."), FontSize = 12, TextWrapping = TextWrapping.Wrap };
            noProjection.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            prStack.Children.Add(noProjection);
        }
        foreach (var pr in detail.Projections)
        {
            var r = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var pill = V.Pill($"{pr.Expected:0.0}  [{pr.LowerBound:0.0} – {pr.UpperBound:0.0}]", "teal");
            DockPanel.SetDock(pill, Dock.Right);
            var hl = new TextBlock { Text = pr.Horizon, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            hl.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            r.Children.Add(pill); r.Children.Add(hl);
            prStack.Children.Add(r);
        }
        rightCol.Children.Add(V.Card(state, prStack));

        // Living Career Timeline
        var tlStack = new StackPanel();
        var tlH = new TextBlock { Text = "⏱ " + state.T("Chronologie Vivante (Clubs, Trophées, Blessures)", "Living Timeline (Clubs, Awards, Injuries)"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        tlH.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        tlStack.Children.Add(tlH);
        foreach (var c in detail.Careers)
            tlStack.Children.Add(TimelineRow($"🏟 {c.ClubName} ({c.Country})", $"{c.StartDate:MMM yyyy} – {(c.EndDate?.ToString("MMM yyyy") ?? state.T("Actuel", "Present"))} · {c.Notes}", "#22B8CF"));
        foreach (var aw in detail.Awards)
            tlStack.Children.Add(TimelineRow($"🏆 {aw.Title}", $"{aw.Season} · {aw.Date:dd/MM/yyyy}", "#E5B95C"));
        foreach (var inj in detail.Injuries)
            tlStack.Children.Add(TimelineRow($"🩹 {inj.Type} ({inj.Severity})", $"{inj.StartDate:dd/MM/yyyy} · {inj.DurationDays} {state.T("jours", "days")}", "#F87171"));
        rightCol.Children.Add(V.Card(state, tlStack));

        // Similar Players
        var simStack = new StackPanel();
        var simH = new TextBlock { Text = "🧬 " + state.T("Joueurs Réels Similaires (Cosinus)", "Similar Real Players (Cosine)"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        simH.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        simStack.Children.Add(simH);
        if (detail.SimilarPlayers.Count == 0)
        {
            var noSimilar = new TextBlock { Text = state.T("Les comparaisons apparaîtront après une évaluation.", "Comparisons will appear after an evaluation."), FontSize = 12, TextWrapping = TextWrapping.Wrap };
            noSimilar.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            simStack.Children.Add(noSimilar);
        }
        foreach (var sim in detail.SimilarPlayers)
        {
            var r = new DockPanel { Margin = new Thickness(0, 5, 0, 5), Cursor = Cursors.Hand };
            var pic = V.CreatePlayerPortrait(sim.PhotoPath, sim.Avatar, 38);
            pic.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(pic, Dock.Left);
            var badge = V.Pill($"{sim.SimilarityPct:0.0}%", "gold");
            DockPanel.SetDock(badge, Dock.Right);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nm = new TextBlock { Text = sim.Name, FontWeight = FontWeights.Bold, FontSize = 12.5 };
            nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            var sub = new TextBlock { Text = $"{sim.Position} · {sim.Club} · OVR {sim.Score:0.0}", FontSize = 11 };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            info.Children.Add(nm); info.Children.Add(sub);
            r.Children.Add(pic); r.Children.Add(badge); r.Children.Add(info);
            r.MouseLeftButtonUp += (_, _) => state.Navigate("player_detail", sim.Id);
            simStack.Children.Add(r);
        }
        rightCol.Children.Add(V.Card(state, simStack));
        Grid.SetColumn(rightCol, 2); grid2.Children.Add(rightCol);

        root.Children.Add(grid2);
        return root;
    }

    private static Border TimelineRow(string title, string sub, string hex)
    {
        var b = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 7), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = V.Hex(hex) };
        b.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
        var sp = new StackPanel();
        var t = new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 12 };
        t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        var s = new TextBlock { Text = sub, FontSize = 11, TextWrapping = TextWrapping.Wrap };
        s.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        sp.Children.Add(t); sp.Children.Add(s);
        b.Child = sp;
        return b;
    }

    // =========================================================================
    // 4. SCOUTING VIEW (Mode Scout)
    // =========================================================================
    public static FrameworkElement BuildScouting(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var players = repo.SearchPlayers();
        var obsList = repo.GetObservations();
        var root = new StackPanel();
        root.Children.Add(PageHeader(state, "NextStar Signature · Field Scouting", state.T("Détection & Observations Terrain", "Field Scouting & Observations"), state.T("Saisissez vos rapports terrain pondérés avec alerte automatique d'écart-type entre scouts.", "Log weighted field observations with automatic multi-scout divergence alerts.")));

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

        // Form Card
        var form = new StackPanel();
        var pCombo = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        foreach (var p in players) pCombo.Items.Add(new ComboBoxItem { Content = $"{p.Name} · {p.Club}", Tag = p.Id });
        if (pCombo.Items.Count > 0) pCombo.SelectedIndex = 0;
        form.Children.Add(V.LabeledField(state.T("Joueur observé", "Observed Player"), pCombo));

        var ctxCombo = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        foreach (var c in Enum.GetValues<ScoutContext>()) ctxCombo.Items.Add(c);
        ctxCombo.SelectedIndex = 0;
        form.Children.Add(V.LabeledField(state.T("Contexte", "Context"), ctxCombo));

        var locBox = V.StyledInput("Stade / Centre d'entraînement");
        form.Children.Add(V.LabeledField(state.T("Lieu", "Venue"), locBox));

        var slTech = new Slider { Minimum = 1, Maximum = 10, Value = 8.5, TickFrequency = 0.5, IsSnapToTickEnabled = true };
        var slPhys = new Slider { Minimum = 1, Maximum = 10, Value = 8.0, TickFrequency = 0.5, IsSnapToTickEnabled = true };
        var slTact = new Slider { Minimum = 1, Maximum = 10, Value = 8.0, TickFrequency = 0.5, IsSnapToTickEnabled = true };
        var slMent = new Slider { Minimum = 1, Maximum = 10, Value = 8.5, TickFrequency = 0.5, IsSnapToTickEnabled = true };
        form.Children.Add(V.LabeledField(state.T("Technique (1-10)", "Technical (1-10)"), slTech));
        form.Children.Add(V.LabeledField(state.T("Physique (1-10)", "Physical (1-10)"), slPhys));
        form.Children.Add(V.LabeledField(state.T("Tactique (1-10)", "Tactical (1-10)"), slTact));
        form.Children.Add(V.LabeledField(state.T("Mental (1-10)", "Mental (1-10)"), slMent));

        var notesBox = V.StyledInput(); notesBox.AcceptsReturn = true; notesBox.Height = 76; notesBox.TextWrapping = TextWrapping.Wrap;
        form.Children.Add(V.LabeledField(state.T("Notes terrain", "Field Notes"), notesBox));

        form.Children.Add(V.ActionButton("✦ " + state.T("Enregistrer l'observation", "Save Observation"), "primary", (_, _) =>
        {
            if ((pCombo.SelectedItem as ComboBoxItem)?.Tag is Guid pid)
            {
                var overall = Math.Round((slTech.Value + slPhys.Value + slTact.Value + slMent.Value) / 4.0, 1);
                repo.AddObservation(new CreateScoutObservationRequest(pid, state.UserName, 1.2, (ScoutContext)ctxCombo.SelectedItem, overall, slTech.Value, slPhys.Value, slTact.Value, slMent.Value, string.IsNullOrWhiteSpace(notesBox.Text) ? "Observation terrain validée." : notesBox.Text, locBox.Text), state.UserName);
                state.ShowToast(state.T("Observation enregistrée", "Observation Saved"), $"{overall:0.0} / 10");
                refresh();
            }
        }));

        var leftCard = V.Card(state, form); Grid.SetColumn(leftCard, 0); g.Children.Add(leftCard);

        // Observations feed
        var feed = new StackPanel();
        var fh = new TextBlock { Text = $"◎ {state.T("Dernières observations", "Recent Observations")} ({obsList.Count})", FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
        fh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        feed.Children.Add(fh);
        foreach (var o in obsList)
        {
            var card = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = V.Hex(o.HasDivergenceAlert ? "#E5B95C" : "#22B8CF") };
            card.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            var sp = new StackPanel();
            var top = new DockPanel();
            var badge = V.Pill($"{o.OverallNote:0.0} / 10", o.OverallNote >= 8.5 ? "green" : "gold");
            DockPanel.SetDock(badge, Dock.Right);
            var nm = new TextBlock { Text = $"{o.PlayerName} · {o.Context}", FontWeight = FontWeights.Bold, FontSize = 13, Cursor = Cursors.Hand };
            nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            nm.MouseLeftButtonUp += (_, _) => state.Navigate("player_detail", o.PlayerId);
            top.Children.Add(badge); top.Children.Add(nm);
            sp.Children.Add(top);
            var sub = new TextBlock { Text = $"{o.ScoutName} · {o.Location} · {o.Date:dd/MM HH:mm}", FontSize = 10.5, Margin = new Thickness(0, 2, 0, 4) };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            var cm = new TextBlock { Text = o.Comment, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            cm.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var statsLine = new TextBlock { Text = $"TEC {o.TechnicalNote:0.0} · PHY {o.PhysicalNote:0.0} · TAC {o.TacticalNote:0.0} · MEN {o.MentalNote:0.0}", FontSize = 10.5, Foreground = V.Hex("#22B8CF"), Margin = new Thickness(0, 5, 0, 0) };
            sp.Children.Add(sub); sp.Children.Add(cm); sp.Children.Add(statsLine);
            card.Child = sp;
            feed.Children.Add(card);
        }
        var rightCard = V.Card(state, feed); Grid.SetColumn(rightCard, 2); g.Children.Add(rightCard);
        root.Children.Add(g);
        return root;
    }

    // =========================================================================
    // 5. COMPARISON VIEW
    // =========================================================================
    private static Guid? cmpA, cmpB;

    public static FrameworkElement BuildComparison(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var players = repo.SearchPlayers();
        var root = new StackPanel();
        if (players.Count < 2) return root;

        cmpA ??= state.SelectedPlayerId ?? players[0].Id;
        cmpB ??= players.First(p => p.Id != cmpA).Id;
        var a = players.FirstOrDefault(p => p.Id == cmpA) ?? players[0];
        var b = players.FirstOrDefault(p => p.Id == cmpB) ?? players[1];

        root.Children.Add(PageHeader(state, "NextStar Core · Head-to-Head", state.T("Comparaison de Profils", "Player Head-to-Head Comparison"),
            state.T("Comparez les vraies cartes FIFA, le radar superposé des 5 piliers et la synergie tactique.", "Compare real-photo FIFA cards, overlaid 5-pillar radar, and tactical synergy."),
            V.ActionButton("⇄ " + state.T("Inverser", "Swap"), "outline", (_, _) => { (cmpA, cmpB) = (cmpB, cmpA); refresh(); })));

        // Selector Row
        var selGrid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 16) };
        var cA = new ComboBox { Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(8, 6, 8, 6) };
        var cB = new ComboBox { Margin = new Thickness(10, 0, 0, 0), Padding = new Thickness(8, 6, 8, 6) };
        foreach (var p in players)
        {
            var scoreLabel = p.Evaluations > 0 ? p.Score.ToString("0.0") : state.T("à évaluer", "unrated");
            cA.Items.Add(new ComboBoxItem { Content = $"{p.Name} ({p.Club} · {scoreLabel})", Tag = p.Id });
            cB.Items.Add(new ComboBoxItem { Content = $"{p.Name} ({p.Club} · {scoreLabel})", Tag = p.Id });
        }
        cA.SelectedIndex = players.FindIndex(x => x.Id == a.Id);
        cB.SelectedIndex = players.FindIndex(x => x.Id == b.Id);
        cA.SelectionChanged += (_, _) => { if ((cA.SelectedItem as ComboBoxItem)?.Tag is Guid g) { cmpA = g; refresh(); } };
        cB.SelectionChanged += (_, _) => { if ((cB.SelectedItem as ComboBoxItem)?.Tag is Guid g) { cmpB = g; refresh(); } };
        selGrid.Children.Add(V.LabeledField("● " + state.T("Joueur A (Turquoise)", "Player A (Teal)"), cA));
        selGrid.Children.Add(V.LabeledField("● " + state.T("Joueur B (Or)", "Player B (Gold)"), cB));
        root.Children.Add(selGrid);

        // Cards + Radar Trio
        var trio = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        trio.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        trio.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        trio.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cardA = V.CreateFifaStarCard(a, state, id => state.Navigate("player_detail", id), 232);
        Grid.SetColumn(cardA, 0); trio.Children.Add(cardA);

        var radarBox = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var axes = new List<(string, double, double)>
        {
            (state.T("Technique", "Tech"), a.Pillars.Technique, b.Pillars.Technique),
            (state.T("Physique", "Phys"), a.Pillars.Physical, b.Pillars.Physical),
            ("Mental", a.Pillars.Mental, b.Pillars.Mental),
            (state.T("Tactique", "Tact"), a.Pillars.Tactical, b.Pillars.Tactical),
            (state.T("Régularité", "Cons"), a.Pillars.Consistency, b.Pillars.Consistency)
        };
        radarBox.Children.Add(V.CreateRadarCanvas(axes, true, state, 275));
        var legend = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        legend.Children.Add(new TextBlock { Text = $"━ {a.Name}   ", Foreground = V.Hex("#22B8CF"), FontWeight = FontWeights.Bold });
        legend.Children.Add(new TextBlock { Text = $"┅ {b.Name}", Foreground = V.Hex("#E5B95C"), FontWeight = FontWeights.Bold });
        radarBox.Children.Add(legend);
        var radarCard = V.Card(state, radarBox, new Thickness(16), new Thickness(12, 0, 12, 0));
        Grid.SetColumn(radarCard, 1); trio.Children.Add(radarCard);

        var cardB = V.CreateFifaStarCard(b, state, id => state.Navigate("player_detail", id), 232);
        cardB.Margin = new Thickness(0);
        Grid.SetColumn(cardB, 2); trio.Children.Add(cardB);
        root.Children.Add(trio);

        // Detailed face-off metrics
        var tbl = new StackPanel();
        (string Lbl, double Va, double Vb, bool HasA, bool HasB)[] rows =
        [
            ("StarScore™", a.Score, b.Score, a.Evaluations > 0, b.Evaluations > 0),
            (state.T("Technique", "Technique"), a.Pillars.Technique, b.Pillars.Technique, a.Evaluations > 0, b.Evaluations > 0),
            (state.T("Physique", "Physical"), a.Pillars.Physical, b.Pillars.Physical, a.Evaluations > 0, b.Evaluations > 0),
            ("Mental", a.Pillars.Mental, b.Pillars.Mental, a.Evaluations > 0, b.Evaluations > 0),
            (state.T("Tactique", "Tactical"), a.Pillars.Tactical, b.Pillars.Tactical, a.Evaluations > 0, b.Evaluations > 0),
            (state.T("Régularité", "Consistency"), a.Pillars.Consistency, b.Pillars.Consistency, a.Evaluations > 0, b.Evaluations > 0),
            (state.T("Buts saisis", "Entered goals"), a.Goals, b.Goals, a.Matches > 0, b.Matches > 0),
            (state.T("Passes Décisives", "Assists"), a.Assists, b.Assists, a.Matches > 0, b.Matches > 0)
        ];
        foreach (var r in rows)
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            var l = new TextBlock { Text = r.Lbl, FontWeight = FontWeights.SemiBold }; l.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var ta = new TextBlock { Text = r.HasA ? r.Va.ToString("0.0") : "—", FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") };
            var tb = new TextBlock { Text = r.HasB ? r.Vb.ToString("0.0") : "—", FontWeight = FontWeights.Bold, Foreground = V.Hex("#E5B95C") };
            var edge = !r.HasA || !r.HasB ? V.Pill("—", "violet") : r.Va > r.Vb ? V.Pill($"{a.Name} (+{r.Va - r.Vb:0.0})", "teal") : r.Vb > r.Va ? V.Pill($"{b.Name} (+{r.Vb - r.Va:0.0})", "gold") : V.Pill("=", "violet");
            Grid.SetColumn(l, 0); Grid.SetColumn(ta, 1); Grid.SetColumn(tb, 2); Grid.SetColumn(edge, 3);
            g.Children.Add(l); g.Children.Add(ta); g.Children.Add(tb); g.Children.Add(edge);
            tbl.Children.Add(g);
        }
        root.Children.Add(V.Card(state, tbl));
        return root;
    }

    // =========================================================================
    // 6. ANALYTICS & REPORTS VIEWS
    // =========================================================================
    public static FrameworkElement BuildAnalytics(NextStarDesktopRepository repo, DesktopAppState state)
    {
        var players = repo.SearchPlayers();
        var root = new StackPanel();
        var ratedPlayers = players.Where(player => player.Evaluations > 0).ToList();
        root.Children.Add(PageHeader(state, "NextStar Intelligence · Observatory", state.T("Statistiques & Analytique", "Academy Statistics & Analytics"),
            state.T("Données de l’effectif et évaluations saisies par votre équipe. Les notes et statistiques externes ne sont pas importées comme des faits.", "Roster data and ratings entered by your team. External ratings and statistics are not presented as facts.")));

        var kpis = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 18) };
        kpis.Children.Add(KpiCard(state, state.T("Pic StarScore™", "Peak StarScore™"), ratedPlayers.Count > 0 ? ratedPlayers.Max(x => x.Score).ToString("0.0") : "—", state.T($"{ratedPlayers.Count} profils évalués", $"{ratedPlayers.Count} profiles evaluated"), "#E5B95C", () => { }));
        kpis.Children.Add(KpiCard(state, state.T("Valeurs renseignées", "Market values entered"), V.FormatEur(players.Sum(x => x.MarketValueEur)), $"{players.Count} " + state.T("profils", "profiles"), "#22B8CF", () => { }));
        var hasMatchStats = players.Any(player => player.Matches > 0);
        kpis.Children.Add(KpiCard(state, state.T("Buts / Passes D.", "Goals / Assists"), hasMatchStats ? $"{players.Sum(x => x.Goals)} / {players.Sum(x => x.Assists)}" : "— / —", hasMatchStats ? state.T("Statistiques saisies", "Entered match data") : state.T("Aucune source officielle reliée", "No official stats source connected"), "#22C55E", () => { }));
            kpis.Children.Add(KpiCard(state, state.T("Âge Moyen", "Average Age"), $"{players.Average(x => x.Age):0.0}", state.T("ans · date de naissance du profil", "yrs · profile date of birth"), "#A78BFA", () => { }));
        root.Children.Add(kpis);

        var posStack = new StackPanel();
        var ph = new TextBlock { Text = state.T("Niveau moyen & effectif par poste", "Average StarScore & Depth by Position"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        ph.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        posStack.Children.Add(ph);
        foreach (var pos in Enum.GetValues<PlayerPosition>())
        {
            var grp = ratedPlayers.Where(x => x.PositionEnum == pos).ToList();
            var rosterCount = players.Count(x => x.PositionEnum == pos);
            var avg = grp.Count > 0 ? grp.Average(x => x.Score) : 0;
            var r = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            var l = new TextBlock { Text = $"{state.PosLabel(pos)} ({rosterCount})", FontWeight = FontWeights.SemiBold }; l.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var pb = new ProgressBar { Value = avg, Maximum = 100, Height = 9, Foreground = V.Hex("#22B8CF"), Margin = new Thickness(10, 0, 10, 0) };
            pb.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
            var v = new TextBlock { Text = grp.Count > 0 ? avg.ToString("0.0") : "—", FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = V.Hex("#E5B95C") };
            Grid.SetColumn(l, 0); Grid.SetColumn(pb, 1); Grid.SetColumn(v, 2);
            r.Children.Add(l); r.Children.Add(pb); r.Children.Add(v);
            posStack.Children.Add(r);
        }
        root.Children.Add(V.Card(state, posStack));
        return root;
    }

    public static FrameworkElement BuildReports(NextStarDesktopRepository repo, DesktopAppState state)
    {
        var players = repo.SearchPlayers();
        var analyses = repo.GetVideoAnalyses();
        var root = new StackPanel();
        root.Children.Add(PageHeader(state, "QuestPDF & ClosedXML Native Engine", state.T("Rapports Constellation & Détections PDF", "Constellation & AI Detection PDF Reports"),
            state.T("Générez des rapports PDF professionnels (avec photo réelle du joueur) et des classeurs Excel directement sur votre PC.", "Generate executive PDF dossiers (with real player portraits) and Excel workbooks directly to disk."),
            V.ActionButton("⇩ " + state.T("Classeur Académie (.xlsx)", "Academy Workbook (.xlsx)"), "primary", (_, _) => DoExportExcel(repo, state, players))));

        var listStack = new StackPanel();
        var h1 = new TextBlock { Text = "📄 " + state.T("Dossiers Joueurs Constellation (PDF)", "Player Constellation Dossiers (PDF)"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        h1.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        listStack.Children.Add(h1);
        foreach (var p in players.Take(10))
        {
            var r = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
            var dl = V.ActionButton("📄 " + state.T("Générer PDF", "Generate PDF"), "outline", (_, _) =>
            {
                var det = repo.GetPlayerDetail(p.Id);
                if (det is not null) ExportPlayerPdf(repo, state, det);
            });
            DockPanel.SetDock(dl, Dock.Right);
            var pic = V.CreatePlayerPortrait(p.PhotoPath, p.Avatar, 36);
            pic.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(pic, Dock.Left);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nm = new TextBlock { Text = $"{p.Name} ({p.Club})", FontWeight = FontWeights.Bold }; nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            var subText = p.Evaluations > 0 ? $"StarScore {p.Score:0.0} · {p.DnaCode} · {state.ArchetypeLabel(p.Archetype)}" : state.T("Fiche à évaluer", "Profile needs evaluation");
            var sub = new TextBlock { Text = subText, FontSize = 11 }; sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            info.Children.Add(nm); info.Children.Add(sub);
            r.Children.Add(dl); r.Children.Add(pic); r.Children.Add(info);
            listStack.Children.Add(r);
        }
        root.Children.Add(V.Card(state, listStack));

        if (analyses.Count > 0)
        {
            var vaStack = new StackPanel();
            var h2 = new TextBlock { Text = "🎯 " + state.T("Rapports de Détection Vidéo Vision AI™", "Vision AI™ Video Talent Reports"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
            h2.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            vaStack.Children.Add(h2);
            foreach (var a in analyses)
            {
                var r = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
                var dl = V.ActionButton("📄 PDF Vision AI", "gold", (_, _) => ExportVideoTalentPdf(repo, state, a));
                DockPanel.SetDock(dl, Dock.Right);
                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var nm = new TextBlock { Text = $"{a.CandidateName} ({a.Age} ans · indice {a.TalentProbabilityPct:0.0}/100)", FontWeight = FontWeights.Bold }; nm.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
                var sub = new TextBlock { Text = $"{a.VerdictBadgeFr} · {a.CreatedAt:dd/MM/yyyy HH:mm}", FontSize = 11 }; sub.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
                info.Children.Add(nm); info.Children.Add(sub);
                r.Children.Add(dl); r.Children.Add(info);
                vaStack.Children.Add(r);
            }
            root.Children.Add(V.Card(state, vaStack));
        }

        return root;
    }

    // =========================================================================
    // 7. SETTINGS, THEME, LANGUAGE, WEIGHTS & SQLITE BACKUP VIEW
    // =========================================================================
    private static PlayerPosition settingsPos = PlayerPosition.Winger;

    public static FrameworkElement BuildSettings(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var root = new StackPanel();
        root.Children.Add(PageHeader(state, "NextStar Desktop Configuration", state.T("Paramètres, Langue, Thème & Pondérations", "Settings, Language, Theme & Weights"),
            state.T("Tout est appliqué en direct et persisté dans votre base locale SQLite.", "All changes apply live and persist to your local SQLite database."),
            V.ActionButton("💾 " + state.T("Sauvegarde SQLite (VACUUM)", "SQLite Backup (VACUUM)"), "gold", async (_, _) =>
            {
                var path = await repo.BackupDatabaseAsync();
                state.ShowToast(state.T("Sauvegarde créée", "Backup Saved"), Path.GetFileName(path));
                refresh();
            })));

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });

        // Left: Language, Theme, Roles, DB Path
        var pref = new StackPanel();
        var lh = new TextBlock { Text = "🌍 " + state.T("Langue & Apparence", "Language & Appearance"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) };
        lh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        pref.Children.Add(lh);

        var langRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        langRow.Children.Add(V.ActionButton("🇫🇷 Français (FR)", !state.IsEn ? "primary" : "outline", (_, _) => state.SetLanguage("fr")));
        langRow.Children.Add(V.ActionButton("🇬🇧 English (EN)", state.IsEn ? "primary" : "outline", (_, _) => state.SetLanguage("en")));
        pref.Children.Add(V.LabeledField(state.T("Langue active", "Active Language"), langRow));

        var themeRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        themeRow.Children.Add(V.ActionButton("🌙 " + state.T("Mode Sombre", "Dark Mode"), state.IsDark ? "primary" : "outline", (_, _) => state.SetTheme("dark", System.Windows.Application.Current.Resources)));
        themeRow.Children.Add(V.ActionButton("☀️ " + state.T("Mode Clair", "Light Mode"), !state.IsDark ? "primary" : "outline", (_, _) => state.SetTheme("light", System.Windows.Application.Current.Resources)));
        pref.Children.Add(V.LabeledField(state.T("Thème Desktop", "Desktop Theme"), themeRow));

        var roleRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        roleRow.Children.Add(V.ActionButton("👑 Admin", state.UserRole == "Admin" ? "gold" : "outline", (_, _) => state.SetRole(state.UserName, "Admin")));
        roleRow.Children.Add(V.ActionButton("◎ Scout", state.UserRole == "Recruiter" ? "gold" : "outline", (_, _) => state.SetRole(state.UserName, "Recruiter")));
        roleRow.Children.Add(V.ActionButton("⚽ Coach", state.UserRole == "Coach" ? "gold" : "outline", (_, _) => state.SetRole(state.UserName, "Coach")));
        roleRow.Children.Add(V.ActionButton("👁 Viewer", state.UserRole == "ReadOnly" ? "gold" : "outline", (_, _) => state.SetRole(state.UserName, "ReadOnly")));
        pref.Children.Add(V.LabeledField(state.T("Rôle utilisateur", "User Role"), roleRow));

        var aiSection = new StackPanel { Margin = new Thickness(0, 4, 0, 14) };
        aiSection.Children.Add(V.ActionButton("🤖 " + state.T("Configurer Moteur IA Vision", "Configure Vision AI Engine"), "gold", (_, _) => VisionDesktopView.OpenAiConfigDialog(repo, state, refresh)));
        aiSection.Children.Add(new TextBlock { Text = $"{state.T("Actif", "Active")}: {repo.AiProvider.GetActiveEngineBadge()}", FontSize = 11, Margin = new Thickness(0, 5, 0, 0) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
        pref.Children.Add(V.LabeledField("NextStar Vision AI™", aiSection));

        var dbInfo = new TextBlock { Text = $"SQLite: {repo.DatabasePath}", FontSize = 11, TextWrapping = TextWrapping.Wrap };
        dbInfo.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        pref.Children.Add(dbInfo);

        var leftCard = V.Card(state, pref); Grid.SetColumn(leftCard, 0); g.Children.Add(leftCard);

        // Right: Weight Editor
        var wStack = new StackPanel();
        var wh = new TextBlock { Text = "⚖ " + state.T("Éditeur de Pondérations StarScore™", "StarScore™ Weights Editor"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        wh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        wStack.Children.Add(wh);

        var posSelect = new ComboBox { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 10) };
        foreach (var pos in Enum.GetValues<PlayerPosition>()) posSelect.Items.Add(new ComboBoxItem { Content = state.PosLabel(pos), Tag = pos });
        posSelect.SelectedIndex = Enum.GetValues<PlayerPosition>().ToList().IndexOf(settingsPos);
        posSelect.SelectionChanged += (_, _) => { if ((posSelect.SelectedItem as ComboBoxItem)?.Tag is PlayerPosition np) { settingsPos = np; refresh(); } };
        wStack.Children.Add(posSelect);

        var weights = new Dictionary<string, double>(repo.Calculator.GetEffectiveWeights(settingsPos));
        var totalLbl = new TextBlock { Text = $"Total: {weights.Values.Sum():0}%", FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#22C55E"), Margin = new Thickness(0, 0, 0, 8) };
        wStack.Children.Add(totalLbl);

        foreach (var key in weights.Keys.ToList())
        {
            var r = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            var kl = new TextBlock { Text = state.CriterionLabel(key), VerticalAlignment = VerticalAlignment.Center }; kl.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var valLbl = new TextBlock { Text = $"{weights[key]:0}%", HorizontalAlignment = HorizontalAlignment.Right, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") };
            var sl = new Slider { Minimum = 0, Maximum = 40, Value = weights[key], TickFrequency = 1, IsSnapToTickEnabled = true };
            var localKey = key;
            sl.ValueChanged += (_, e) =>
            {
                weights[localKey] = Math.Round(e.NewValue);
                valLbl.Text = $"{weights[localKey]:0}%";
                var sum = weights.Values.Sum();
                totalLbl.Text = $"Total: {sum:0}%";
                totalLbl.Foreground = Math.Abs(sum - 100) < 0.1 ? V.Hex("#22C55E") : V.Hex("#F87171");
            };
            Grid.SetColumn(kl, 0); Grid.SetColumn(sl, 1); Grid.SetColumn(valLbl, 2);
            r.Children.Add(kl); r.Children.Add(sl); r.Children.Add(valLbl);
            wStack.Children.Add(r);
        }

        var wBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        wBtns.Children.Add(V.ActionButton("✓ " + state.T("Enregistrer (100%)", "Save Weights"), "primary", (_, _) =>
        {
            var (ok, err) = repo.SaveWeights(settingsPos, weights, state.UserName);
            state.ShowToast(ok ? state.T("Enregistré", "Saved") : state.T("Erreur", "Error"), ok ? state.PosLabel(settingsPos) : err, ok ? "success" : "error");
            if (ok) refresh();
        }));
        wBtns.Children.Add(V.ActionButton("↺ " + state.T("Par défaut", "Reset"), "outline", (_, _) =>
        {
            repo.ResetWeights(state.UserName);
            state.ShowToast(state.T("Réinitialisé", "Reset"), "Default weights restored", "info");
            refresh();
        }));
        wStack.Children.Add(wBtns);

        var rightCard = V.Card(state, wStack); Grid.SetColumn(rightCard, 2); g.Children.Add(rightCard);
        root.Children.Add(g);

        // Audit Trail
        var logs = repo.GetAuditLogs(15);
        var auditStack = new StackPanel();
        var ah = new TextBlock { Text = "🛡 " + state.T("Journal d'Audit SQLite (Traçabilité)", "SQLite Audit Trail"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        ah.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        auditStack.Children.Add(ah);
        foreach (var lg in logs)
        {
            var t = new TextBlock { Text = $"[{lg.Timestamp:dd/MM HH:mm}] ({lg.Action}) {lg.UserName} — {lg.Summary}", FontSize = 11.5, Margin = new Thickness(0, 3, 0, 3) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            auditStack.Children.Add(t);
        }
        root.Children.Add(V.Card(state, auditStack));
        return root;
    }

    // =========================================================================
    // DIALOGS & FILE EXPORTS (Native Windows Dialogs)
    // =========================================================================
    public static void OpenCreatePlayerDialog(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var win = CreateModalWindow(state, state.T("Nouveau Joueur & Photo Réelle", "New Player & Real Portrait"), 540, 620);
        var sp = new StackPanel { Margin = new Thickness(20) };
        var tbFirst = V.StyledInput(); var tbLast = V.StyledInput();
        var tbClub = V.StyledInput(); var tbNat = V.StyledInput();
        var tbYear = V.StyledInput(); var tbHeight = V.StyledInput(); var tbWeight = V.StyledInput();
        var posCombo = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        foreach (var pos in Enum.GetValues<PlayerPosition>()) posCombo.Items.Add(pos);
        posCombo.SelectedItem = PlayerPosition.Winger;

        string? pickedPhoto = null;
        var photoLbl = new TextBlock { Text = state.T("Aucune photo sélectionnée (avatar FIFA généré auto)", "No photo selected (auto FIFA avatar)"), FontSize = 11, Margin = new Thickness(0, 4, 0, 10) };
        photoLbl.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        var pickBtn = V.ActionButton("📷 " + state.T("Choisir une vraie photo (.jpg/.png)", "Pick Real Photo (.jpg/.png)"), "outline", (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp" };
            if (dlg.ShowDialog() == true) { pickedPhoto = dlg.FileName; photoLbl.Text = $"✓ {Path.GetFileName(pickedPhoto)}"; }
        });

        var row1 = new UniformGrid { Columns = 2 };
        row1.Children.Add(V.LabeledField(state.T("Prénom", "First Name"), tbFirst));
        row1.Children.Add(V.LabeledField(state.T("Nom", "Last Name"), tbLast));
        sp.Children.Add(row1);

        var row2 = new UniformGrid { Columns = 2 };
        row2.Children.Add(V.LabeledField("Club", tbClub));
        row2.Children.Add(V.LabeledField(state.T("Nationalité", "Nationality"), tbNat));
        sp.Children.Add(row2);

        var row3 = new UniformGrid { Columns = 3 };
        row3.Children.Add(V.LabeledField(state.T("Année naiss.", "Birth Year"), tbYear));
        row3.Children.Add(V.LabeledField(state.T("Taille (cm)", "Height"), tbHeight));
        row3.Children.Add(V.LabeledField(state.T("Poids (kg)", "Weight"), tbWeight));
        sp.Children.Add(row3);

        sp.Children.Add(V.LabeledField(state.T("Poste principal", "Primary Position"), posCombo));
        sp.Children.Add(pickBtn); sp.Children.Add(photoLbl);

        var errText = new TextBlock { Foreground = V.Hex("#F87171"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(errText);

        sp.Children.Add(V.ActionButton("✓ " + state.T("Créer le joueur", "Create Player"), "primary", (_, _) =>
        {
            if (!int.TryParse(tbYear.Text, out var yr) || yr < 1980 || yr > DateTime.UtcNow.Year - 8
                || !int.TryParse(tbHeight.Text, out var h) || h is < 140 or > 230
                || !decimal.TryParse(tbWeight.Text, out var w) || w is < 35 or > 150)
            {
                errText.Text = state.T("Vérifiez l’année de naissance, la taille (140–230 cm) et le poids (35–150 kg).", "Check the birth year, height (140–230 cm), and weight (35–150 kg).");
                return;
            }
            var (created, err) = repo.CreatePlayer(new CreatePlayerRequest(tbFirst.Text, tbLast.Text, new DateOnly(yr, 5, 14), tbNat.Text, h, w, (PlayerPosition)posCombo.SelectedItem, null, tbClub.Text, PhotoPath: pickedPhoto), null, state.UserName);
            if (created is not null)
            {
                state.ShowToast(state.T("Joueur créé", "Player Created"), $"{created.Name} · {state.T("à évaluer", "awaiting evaluation")}");
                win.Close();
                refresh();
            }
            else errText.Text = err ?? "Vérifiez les champs.";
        }));

        win.Content = new ScrollViewer { Content = sp };
        win.ShowDialog();
    }

    private static void OpenEditPlayerDialog(NextStarDesktopRepository repo, DesktopAppState state, PlayerDetailDto det, Action refresh)
    {
        var p = det.Player;
        var win = CreateModalWindow(state, state.T("Modifier le dossier joueur", "Edit Player File"), 540, 740);
        var sp = new StackPanel { Margin = new Thickness(20) };
        var parts = p.Name.Split(' ', 2);
        var tbFirst = V.StyledInput(parts[0]); var tbLast = V.StyledInput(parts.Length > 1 ? parts[1] : "");
        var tbClub = V.StyledInput(p.Club); var tbNat = V.StyledInput(p.Nationality);
        var birthPicker = new DatePicker { SelectedDate = p.BirthDate.ToDateTime(TimeOnly.MinValue) };
        var tbHeight = V.StyledInput(p.HeightCm > 0 ? p.HeightCm.ToString() : "");
        var tbWeight = V.StyledInput(p.WeightKg > 0 ? p.WeightKg.ToString("0.#") : "");
        var tbMarketValue = V.StyledInput(p.MarketValueEur > 0 ? p.MarketValueEur.ToString("0") : "");
        var contractPicker = new DatePicker { SelectedDate = p.ContractEndDate?.ToDateTime(TimeOnly.MinValue) };
        var stCombo = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        foreach (var st in Enum.GetValues<PlayerStatus>()) stCombo.Items.Add(st);
        Enum.TryParse<PlayerStatus>(p.Status, out var curSt); stCombo.SelectedItem = curSt;

        string? pickedPhoto = p.PhotoPath;
        var currentAvatar = p.Avatar;
        var avatarPreviewHost = new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 10) };
        void RefreshAvatarPreview() => avatarPreviewHost.Child = V.CreateVectorFifaPortrait(currentAvatar, 84);
        RefreshAvatarPreview();

        var photoLbl = new TextBlock { Text = string.IsNullOrWhiteSpace(pickedPhoto) ? state.T("Avatar vectoriel FIFA actif", "Vector FIFA Avatar active") : Path.GetFileName(pickedPhoto), FontSize = 11, Margin = new Thickness(0, 4, 0, 10) };
        photoLbl.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        sp.Children.Add(V.LabeledField(state.T("Prénom", "First Name"), tbFirst));
        sp.Children.Add(V.LabeledField(state.T("Nom", "Last Name"), tbLast));
        sp.Children.Add(V.LabeledField(state.T("Date de naissance", "Date of birth"), birthPicker));
        var physicalRow = new UniformGrid { Columns = 2 };
        physicalRow.Children.Add(V.LabeledField(state.T("Taille (cm)", "Height (cm)"), tbHeight));
        physicalRow.Children.Add(V.LabeledField(state.T("Poids (kg)", "Weight (kg)"), tbWeight));
        sp.Children.Add(physicalRow);
        sp.Children.Add(V.LabeledField("Club", tbClub));
        sp.Children.Add(V.LabeledField(state.T("Nationalité", "Nationality"), tbNat));
        sp.Children.Add(V.LabeledField(state.T("Valeur de marché (€)", "Market value (€)"), tbMarketValue));
        sp.Children.Add(V.LabeledField(state.T("Fin de contrat", "Contract end"), contractPicker));
        sp.Children.Add(V.LabeledField(state.T("Statut", "Status"), stCombo));

        var photoRow = new WrapPanel();
        photoRow.Children.Add(V.ActionButton("📷 " + state.T("Choisir vraie photo", "Pick Real Photo"), "outline", (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp" };
            if (dlg.ShowDialog() == true) { pickedPhoto = dlg.FileName; photoLbl.Text = $"✓ {Path.GetFileName(pickedPhoto)}"; }
        }));
        photoRow.Children.Add(V.ActionButton("🎨 " + state.T("Utiliser Avatar FIFA", "Use FIFA Vector Avatar"), "outline", (_, _) =>
        {
            pickedPhoto = "";
            photoLbl.Text = state.T("✓ Mode Avatar FIFA personnalisé activé", "✓ Custom FIFA Avatar mode active");
        }));
        sp.Children.Add(photoRow);
        sp.Children.Add(photoLbl);

        // Interactive FIFA Avatar Customizer
        var avGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 4, 0, 8) };
        var hairCombo = new ComboBox { ItemsSource = new[] { "short", "fade", "afro", "curls", "braids" }, SelectedItem = currentAvatar.HairStyle, Padding = new Thickness(6) };
        var patternCombo = new ComboBox { ItemsSource = new[] { "solid", "stripes", "hoop" }, SelectedItem = currentAvatar.JerseyPattern, Padding = new Thickness(6) };
        var beardCombo = new ComboBox { ItemsSource = new[] { "none", "beard", "goatee" }, SelectedItem = currentAvatar.FacialHair, Padding = new Thickness(6) };
        var kit1Box = V.StyledInput(currentAvatar.JerseyPrimary);
        var kit2Box = V.StyledInput(currentAvatar.JerseySecondary);
        var numBox = V.StyledInput(currentAvatar.ShirtNumber.ToString());

        void SyncAvatar()
        {
            int sn = int.TryParse(numBox.Text, out var parsedSn) ? Math.Clamp(parsedSn, 1, 99) : currentAvatar.ShirtNumber;
            currentAvatar = currentAvatar with
            {
                HairStyle = hairCombo.SelectedItem?.ToString() ?? "short",
                JerseyPattern = patternCombo.SelectedItem?.ToString() ?? "solid",
                FacialHair = beardCombo.SelectedItem?.ToString() ?? "none",
                JerseyPrimary = string.IsNullOrWhiteSpace(kit1Box.Text) ? "#0B1F3A" : kit1Box.Text.Trim(),
                JerseySecondary = string.IsNullOrWhiteSpace(kit2Box.Text) ? "#E5B95C" : kit2Box.Text.Trim(),
                ShirtNumber = sn
            };
            RefreshAvatarPreview();
        }
        hairCombo.SelectionChanged += (_, _) => SyncAvatar();
        patternCombo.SelectionChanged += (_, _) => SyncAvatar();
        beardCombo.SelectionChanged += (_, _) => SyncAvatar();
        kit1Box.TextChanged += (_, _) => SyncAvatar();
        kit2Box.TextChanged += (_, _) => SyncAvatar();
        numBox.TextChanged += (_, _) => SyncAvatar();

        avGrid.Children.Add(V.LabeledField(state.T("Coiffure FIFA", "Hairstyle"), hairCombo));
        avGrid.Children.Add(V.LabeledField(state.T("Motif maillot", "Kit Pattern"), patternCombo));
        avGrid.Children.Add(V.LabeledField(state.T("Barbe", "Facial Hair"), beardCombo));
        avGrid.Children.Add(V.LabeledField(state.T("Couleur maillot 1", "Kit Primary"), kit1Box));
        avGrid.Children.Add(V.LabeledField(state.T("Couleur maillot 2", "Kit Secondary"), kit2Box));
        avGrid.Children.Add(V.LabeledField(state.T("Numéro #", "Shirt #"), numBox));
        sp.Children.Add(avGrid);
        sp.Children.Add(avatarPreviewHost);

        sp.Children.Add(V.ActionButton("✓ " + state.T("Enregistrer", "Save Changes"), "primary", (_, _) =>
        {
            if ((!string.IsNullOrWhiteSpace(tbHeight.Text) && !int.TryParse(tbHeight.Text, out _))
                || (!string.IsNullOrWhiteSpace(tbWeight.Text) && !decimal.TryParse(tbWeight.Text, out _))
                || (!string.IsNullOrWhiteSpace(tbMarketValue.Text) && !decimal.TryParse(tbMarketValue.Text, out _)))
            {
                MessageBox.Show(state.T("Vérifiez la taille, le poids et la valeur de marché.", "Check the height, weight, and market value."));
                return;
            }
            SyncAvatar();
            var height = int.TryParse(tbHeight.Text, out var parsedHeight) && parsedHeight >= 140 ? parsedHeight : 178;
            var weight = decimal.TryParse(tbWeight.Text, out var parsedWeight) && parsedWeight >= 35 ? parsedWeight : 72m;
            var marketValue = decimal.TryParse(tbMarketValue.Text, out var parsedMarketValue) ? parsedMarketValue : 0;
            var birthDate = birthPicker.SelectedDate is DateTime selectedBirthDate ? DateOnly.FromDateTime(selectedBirthDate) : p.BirthDate;
            var approximateBirthDate = p.BirthDateApproximate && birthDate == p.BirthDate;
            DateOnly? contractEnd = contractPicker.SelectedDate is DateTime selectedContractEnd ? DateOnly.FromDateTime(selectedContractEnd) : null;
            var (upd, err) = repo.UpdatePlayer(p.Id, new UpdatePlayerRequest(tbFirst.Text, tbLast.Text, birthDate, tbNat.Text, height, weight, p.PositionEnum, p.SecondaryPositionEnum, tbClub.Text, (PlayerStatus)stCombo.SelectedItem, p.PreferredFoot, currentAvatar.ShirtNumber, marketValue, contractEnd, currentAvatar, pickedPhoto, approximateBirthDate), state.UserName);
            if (upd is not null)
            {
                state.ShowToast(state.T("Profil mis à jour", "Profile Updated"), upd.Player.Name);
                win.Close();
                refresh();
            }
            else MessageBox.Show(err ?? "Erreur");
        }));
        win.Content = new ScrollViewer { Content = sp };
        win.ShowDialog();
    }

    private static void OpenEvaluationDialog(NextStarDesktopRepository repo, DesktopAppState state, PlayerDetailDto det, Action refresh)
    {
        var e = det.LatestEvaluation;
        var win = CreateModalWindow(state, $"★ {state.T("Nouvelle Évaluation", "New Evaluation")} — {det.Player.Name}", 520, 620);
        var sp = new StackPanel { Margin = new Thickness(20) };
        Slider MakeSl(string lbl, double val) { var sl = new Slider { Minimum = 40, Maximum = 99, Value = Math.Clamp(val, 40, 99), IsSnapToTickEnabled = true, TickFrequency = 1 }; sp.Children.Add(V.LabeledField($"{lbl}", sl)); return sl; }
        var sSpd = MakeSl(state.CriterionLabel("Vitesse"), e.Speed);
        var sEnd = MakeSl(state.CriterionLabel("Endurance"), e.Endurance);
        var sTec = MakeSl(state.CriterionLabel("Technique"), e.Technique);
        var sDri = MakeSl(state.CriterionLabel("Dribble"), e.Dribbling);
        var sPas = MakeSl(state.CriterionLabel("Passe"), e.Passing);
        var sSho = MakeSl(state.CriterionLabel("Tir"), e.Shooting);
        var sVis = MakeSl(state.CriterionLabel("Vision"), e.Vision);
        var sTac = MakeSl(state.CriterionLabel("Tactique"), e.Tactics);
        var sDis = MakeSl(state.CriterionLabel("Discipline"), e.Discipline);
        var sCon = MakeSl(state.CriterionLabel("Régularité"), e.Consistency);
        var cmt = V.StyledInput("Évaluation actualisée NextStar Desktop.");
        sp.Children.Add(V.LabeledField(state.T("Commentaire", "Comment"), cmt));
        sp.Children.Add(V.ActionButton("✓ " + state.T("Valider l'évaluation", "Save Evaluation"), "primary", (_, _) =>
        {
            repo.AddEvaluation(det.Player.Id, new CreateEvaluationRequest(sSpd.Value, sEnd.Value, sTec.Value, sDri.Value, sPas.Value, sSho.Value, sVis.Value, sTac.Value, sDis.Value, sCon.Value, cmt.Text, e.Reflexes, e.Positioning, e.Distribution, e.Saves, e.Handling, state.UserName), state.UserName);
            state.ShowToast(state.T("Évaluation enregistrée", "Evaluation Logged"), det.Player.Name);
            win.Close(); refresh();
        }));
        win.Content = new ScrollViewer { Content = sp };
        win.ShowDialog();
    }

    private static void OpenCareerDialog(NextStarDesktopRepository repo, DesktopAppState state, Guid pid, Action refresh)
    {
        var win = CreateModalWindow(state, "🏟 " + state.T("Ajouter une étape de carrière", "Add Career Stage"), 440, 380);
        var sp = new StackPanel { Margin = new Thickness(20) };
        var club = V.StyledInput(); var country = V.StyledInput("France"); var yrStart = V.StyledInput("2022"); var yrEnd = V.StyledInput("2024"); var notes = V.StyledInput();
        sp.Children.Add(V.LabeledField("Club", club)); sp.Children.Add(V.LabeledField(state.T("Pays", "Country"), country));
        sp.Children.Add(V.LabeledField(state.T("Année début", "Start Year"), yrStart)); sp.Children.Add(V.LabeledField(state.T("Année fin", "End Year"), yrEnd));
        sp.Children.Add(V.LabeledField("Notes", notes));
        sp.Children.Add(V.ActionButton("✓ " + state.T("Ajouter", "Add"), "primary", (_, _) =>
        {
            int s = int.TryParse(yrStart.Text, out var sy) ? sy : 2022;
            DateOnly? e = int.TryParse(yrEnd.Text, out var ey) ? new DateOnly(ey, 6, 30) : null;
            var (d, err) = repo.AddCareer(pid, new CreateCareerEntryRequest(club.Text, country.Text, new DateOnly(s, 7, 1), e, ArrivalType.Transfer, null, notes.Text), state.UserName);
            if (d is not null) { state.ShowToast(state.T("Carrière mise à jour", "Career Updated"), club.Text); win.Close(); refresh(); }
            else MessageBox.Show(err);
        }));
        win.Content = new ScrollViewer { Content = sp }; win.ShowDialog();
    }

    private static void OpenInjuryDialog(NextStarDesktopRepository repo, DesktopAppState state, Guid pid, Action refresh)
    {
        var win = CreateModalWindow(state, "🩹 " + state.T("Enregistrer une blessure", "Log Injury"), 420, 320);
        var sp = new StackPanel { Margin = new Thickness(20) };
        var type = V.StyledInput("Élongation musculaire"); var notes = V.StyledInput("Suivi staff médical");
        sp.Children.Add(V.LabeledField(state.T("Type", "Type"), type)); sp.Children.Add(V.LabeledField("Notes", notes));
        sp.Children.Add(V.ActionButton("✓ " + state.T("Enregistrer", "Save"), "primary", (_, _) =>
        {
            repo.AddInjury(pid, new CreateInjuryRequest(type.Text, InjurySeverity.Moderate, DateOnly.FromDateTime(DateTime.UtcNow), null, notes.Text), state.UserName);
            state.ShowToast(state.T("Blessure enregistrée", "Injury Logged"), type.Text, "warning");
            win.Close(); refresh();
        }));
        win.Content = sp; win.ShowDialog();
    }

    private static void OpenAwardDialog(NextStarDesktopRepository repo, DesktopAppState state, Guid pid, Action refresh)
    {
        var win = CreateModalWindow(state, "🏆 " + state.T("Ajouter un trophée", "Add Award"), 420, 300);
        var sp = new StackPanel { Margin = new Thickness(20) };
        var title = V.StyledInput("Meilleur Joueur du Mois"); var season = V.StyledInput("2026-2027");
        sp.Children.Add(V.LabeledField(state.T("Trophée", "Award"), title)); sp.Children.Add(V.LabeledField(state.T("Saison", "Season"), season));
        sp.Children.Add(V.ActionButton("✓ " + state.T("Ajouter", "Add"), "gold", (_, _) =>
        {
            repo.AddAward(pid, new CreateAwardRequest(season.Text, title.Text, AwardLevel.Individual, DateOnly.FromDateTime(DateTime.UtcNow)), state.UserName);
            state.ShowToast(state.T("Trophée ajouté", "Award Added"), title.Text);
            win.Close(); refresh();
        }));
        win.Content = sp; win.ShowDialog();
    }

    public static void ExportPlayerPdf(NextStarDesktopRepository repo, DesktopAppState state, PlayerDetailDto detail)
    {
        var dlg = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = $"NextStar_Constellation_{detail.Player.Name.Replace(' ', '_')}.pdf" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllBytes(dlg.FileName, repo.PdfGenerator.GeneratePlayerReport(detail, state.Language));
        state.ShowToast("PDF Constellation", Path.GetFileName(dlg.FileName));
        OpenFileWithShell(dlg.FileName);
    }

    public static void ExportVideoTalentPdf(NextStarDesktopRepository repo, DesktopAppState state, VideoTalentAnalysisRecord rec)
    {
        var dlg = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = $"NextStar_VisionAI_{rec.CandidateName.Replace(' ', '_')}.pdf" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllBytes(dlg.FileName, repo.PdfGenerator.GenerateVideoTalentReport(rec, state.Language));
        state.ShowToast("PDF Vision AI™", Path.GetFileName(dlg.FileName));
        OpenFileWithShell(dlg.FileName);
    }

    private static void DoExportExcel(NextStarDesktopRepository repo, DesktopAppState state, List<PlayerCardDto> list)
    {
        var dlg = new SaveFileDialog { Filter = "Excel Workbook|*.xlsx", FileName = $"NextStar_Players_{DateTime.Now:yyyyMMdd}.xlsx" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllBytes(dlg.FileName, repo.ExcelCsv.ExportPlayersExcel(list));
        state.ShowToast("Excel (.xlsx)", Path.GetFileName(dlg.FileName));
        OpenFileWithShell(dlg.FileName);
    }

    private static void DoExportCsv(NextStarDesktopRepository repo, DesktopAppState state, List<PlayerCardDto> list)
    {
        var dlg = new SaveFileDialog { Filter = "CSV|*.csv", FileName = $"NextStar_Players_{DateTime.Now:yyyyMMdd}.csv" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllBytes(dlg.FileName, repo.ExcelCsv.ExportPlayersCsv(list));
        state.ShowToast("CSV", Path.GetFileName(dlg.FileName));
    }

    private static void DoImportCsv(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var dlg = new OpenFileDialog { Filter = "CSV|*.csv" };
        if (dlg.ShowDialog() != true) return;
        var res = repo.ImportCsvFile(File.ReadAllText(dlg.FileName), state.UserName);
        if (res.Committed) { state.ShowToast(state.T("Import CSV réussi", "CSV Imported"), $"{res.ImportedCount} joueurs ajoutés"); refresh(); }
        else MessageBox.Show(string.Join("\n", res.Errors.Select(e => $"Ligne {e.LineNumber}: {e.Error}")), "Validation CSV");
    }

    public static Window CreateModalWindow(DesktopAppState state, string title, double w, double h)
    {
        var win = new Window
        {
            Title = title,
            Width = w,
            Height = h,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = System.Windows.Application.Current.MainWindow,
            ResizeMode = ResizeMode.NoResize
        };
        win.SetResourceReference(Window.BackgroundProperty, "BgCard");
        return win;
    }
}
