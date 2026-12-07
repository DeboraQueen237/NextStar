using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NextStar.Desktop.Controls;
using NextStar.Desktop.Services;
using NextStar.Domain;
using NextStar.Engine;
using NextStar.Infrastructure.Services;
using NextStar.Shared;
using V = NextStar.Desktop.Controls.VisualControlsFactory;

namespace NextStar.Desktop.Views;

public sealed class ArenaDesktopView : UserControl
{
    private readonly NextStarDesktopRepository repo;
    private readonly DesktopAppState state;
    private readonly List<PlayerCardDto> allPlayers;

    private string activeTab = "lineup";
    private string formation = "4-3-3";
    private LineupOptimizationResult lineup;
    private List<LineupSlotAssignment> slots;
    private int? selectedSlotIdx;

    // Simulation & Monte Carlo
    private int simSeed = 4242, awayStrength = 82, pressing = 62, blockHeight = 58, tempo = 64;
    private DetailedArenaSimulation? simResult;

    // Eco-CPU Capped 30 FPS Playable FIFA Match State
    private Canvas? gameCanvas;
    private TextBlock? hudScoreTxt, hudInfoTxt;
    private DispatcherTimer? gameTimer;
    private bool gameRunning;
    private DateTime lastTick;
    private double matchClock;
    private int homeGoals, awayGoals, ctrlIdx = 9;
    private double ballX = 430, ballY = 250, ballVx, ballVy;
    private int? ballOwnerHome, ballOwnerAway;
    private readonly HashSet<Key> pressedKeys = [];
    private readonly List<PitchActor> homeActors = [];
    private readonly List<PitchActor> awayActors = [];
    private readonly Random rng = new();

    // Coaching Academy
    private CoachingScenario selectedScenario = CoachingAcademyEngine.Scenarios[0];
    private CoachingEvaluation? coachEval;

    private sealed class PitchActor
    {
        public string Name = "";
        public int Num;
        public bool IsGk;
        public double X, Y, BaseX, BaseY, Speed = 82, Passing = 82, Shooting = 82, Stamina = 100;
        public string Kit = "#0B1F3A";
    }

    public ArenaDesktopView(NextStarDesktopRepository repo, DesktopAppState state)
    {
        this.repo = repo;
        this.state = state;
        allPlayers = repo.SearchPlayers();
        lineup = repo.Optimizer.OptimizeSquad(ToInputs(), formation);
        slots = lineup.Assignments.ToList();
        Unloaded += (_, _) => StopGameLoop();
        Rebuild();
    }

    private List<ArenaPlayerInput> ToInputs() => allPlayers.Select(p => new ArenaPlayerInput(
        p.Id, p.Name, p.Avatar.ShirtNumber, p.PositionEnum, p.SecondaryPositionEnum, p.Score,
        p.FifaStats.Pace, p.FifaStats.Physical, p.Pillars.Technique, p.FifaStats.Dribbling,
        p.FifaStats.Passing, p.FifaStats.Shooting, p.Pillars.Mental, p.Pillars.Tactical,
        p.Status == "Injured", 0, p.Avatar.SkinTone, p.Avatar.HairStyle, p.Avatar.HairColor,
        p.Avatar.JerseyPrimary, p.Avatar.JerseySecondary)).ToList();

    private void Rebuild()
    {
        StopGameLoop();
        var root = new StackPanel();

        // Header
        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var pill = V.Pill($"★ XI {lineup.OverallRating:0.0} · {formation}", "gold");
        DockPanel.SetDock(pill, Dock.Right);
        var titles = new StackPanel();
        titles.Children.Add(new TextBlock { Text = "NEXTSTAR ARENA · NATIVE ECO-FPS WPF ENGINE", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") });
        var h1 = new TextBlock { Text = state.T("Composition, Simulation Monte-Carlo, Jeu FIFA & Coaching", "Lineup Optimizer, Monte-Carlo Sim, Playable FIFA & Coaching"), FontSize = 24, FontWeight = FontWeights.ExtraBold };
        h1.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        titles.Children.Add(h1);
        hdr.Children.Add(pill); hdr.Children.Add(titles);
        root.Children.Add(hdr);

        // Tabs
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        tabs.Children.Add(V.ActionButton("🧩 " + state.T("Composition Optimale", "Lineup Optimizer"), activeTab == "lineup" ? "primary" : "outline", (_, _) => { activeTab = "lineup"; Rebuild(); }));
        tabs.Children.Add(V.ActionButton("📊 " + state.T("Simulation & Monte-Carlo (500x)", "Sim & Monte-Carlo (500x)"), activeTab == "sim" ? "primary" : "outline", (_, _) => { activeTab = "sim"; RunSim(); Rebuild(); }));
        tabs.Children.Add(V.ActionButton("🎮 " + state.T("Mode Jeu FIFA (60 FPS)", "FIFA Play Mode (60 FPS)"), activeTab == "play" ? "gold" : "outline", (_, _) => { activeTab = "play"; Rebuild(); }));
        tabs.Children.Add(V.ActionButton("🎓 " + state.T("Académie Coaching", "Coaching Academy"), activeTab == "coaching" ? "primary" : "outline", (_, _) => { activeTab = "coaching"; Rebuild(); }));
        root.Children.Add(tabs);

        root.Children.Add(activeTab switch
        {
            "sim" => BuildSimTab(),
            "play" => BuildPlayTab(),
            "coaching" => BuildCoachingTab(),
            _ => BuildLineupTab()
        });

        Content = root;
    }

    private UIElement BuildLineupTab()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });

        var left = new StackPanel();
        var fBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        foreach (var f in FormationOptimizer.Formations.Keys)
            fBar.Children.Add(V.ActionButton(f, formation == f ? "primary" : "outline", (_, _) => { formation = f; lineup = repo.Optimizer.OptimizeSquad(ToInputs(), formation); slots = lineup.Assignments.ToList(); selectedSlotIdx = null; Rebuild(); }));
        fBar.Children.Add(V.ActionButton("⚡ Auto-Optimiser", "gold", (_, _) => { lineup = repo.Optimizer.OptimizeSquad(ToInputs(), formation); slots = lineup.Assignments.ToList(); selectedSlotIdx = null; Rebuild(); }));
        left.Children.Add(fBar);

        // Native WPF Football Pitch with Real Player Photos!
        var pitch = new Canvas { Width = 640, Height = 460, ClipToBounds = true, Background = new LinearGradientBrush(Color.FromRgb(14, 98, 70), Color.FromRgb(20, 126, 89), 90) };
        var pitchBorder = new Border { CornerRadius = new CornerRadius(14), BorderBrush = V.Hex("#289970"), BorderThickness = new Thickness(3), Child = pitch, HorizontalAlignment = HorizontalAlignment.Left };
        pitch.Children.Add(new Rectangle { Width = 608, Height = 428, Stroke = V.Hex("#FFFFFF77"), StrokeThickness = 2, Margin = new Thickness(16) });
        pitch.Children.Add(new Line { X1 = 16, X2 = 624, Y1 = 230, Y2 = 230, Stroke = V.Hex("#FFFFFF77"), StrokeThickness = 2 });
        var circle = new Ellipse { Width = 92, Height = 92, Stroke = V.Hex("#FFFFFF77"), StrokeThickness = 2 };
        Canvas.SetLeft(circle, 274); Canvas.SetTop(circle, 184);
        pitch.Children.Add(circle);

        foreach (var sl in slots)
        {
            var card = sl.Player is not null ? allPlayers.FirstOrDefault(x => x.Id == sl.Player.Id) : null;
            var token = new Border
            {
                Background = V.Hex("#081629DD"),
                BorderBrush = selectedSlotIdx == sl.SlotIndex ? V.Hex("#22B8CF") : V.Hex("#E5B95C"),
                BorderThickness = new Thickness(selectedSlotIdx == sl.SlotIndex ? 2.5 : 1.5),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand
            };
            var ts = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            if (card is not null)
            {
                var pic = V.CreatePlayerPortrait(card.PhotoPath, card.Avatar, 30);
                pic.HorizontalAlignment = HorizontalAlignment.Center;
                ts.Children.Add(pic);
            }
            ts.Children.Add(new TextBlock { Text = $"{sl.SlotCode} {sl.EffectiveRating:0}", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = V.Hex("#7CE8F8"), HorizontalAlignment = HorizontalAlignment.Center });
            ts.Children.Add(new TextBlock { Text = sl.Player?.Name.Split(' ').LastOrDefault() ?? "—", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            token.Child = ts;
            Canvas.SetLeft(token, sl.PitchX / 100.0 * 640 - 38);
            Canvas.SetTop(token, sl.PitchY / 100.0 * 460 - 30);
            int idx = sl.SlotIndex;
            token.MouseLeftButtonUp += (_, _) => OnSlotClicked(idx);
            pitch.Children.Add(token);
        }
        left.Children.Add(pitchBorder);
        var leftCard = V.Card(state, left); Grid.SetColumn(leftCard, 0); g.Children.Add(leftCard);

        // Right: Line Ratings + Alternatives
        var right = new StackPanel();
        var ratCard = new StackPanel();
        var rh = new TextBlock { Text = state.T("Notes par Ligne & Collectif", "Line Ratings & Chemistry"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) };
        rh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        ratCard.Children.Add(rh);
        void AddBar(string lbl, double val, string hex)
        {
            var r = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            var l = new TextBlock { Text = lbl, FontWeight = FontWeights.SemiBold }; l.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var pb = new ProgressBar { Value = val, Maximum = 100, Height = 8, Foreground = V.Hex(hex), Margin = new Thickness(6, 0, 6, 0) };
            pb.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
            var v = new TextBlock { Text = val.ToString("0.0"), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = V.Hex(hex) };
            Grid.SetColumn(l, 0); Grid.SetColumn(pb, 1); Grid.SetColumn(v, 2);
            r.Children.Add(l); r.Children.Add(pb); r.Children.Add(v);
            ratCard.Children.Add(r);
        }
        AddBar(state.T("Attaque", "Attack"), lineup.AttackRating, "#E5B95C");
        AddBar(state.T("Milieu", "Midfield"), lineup.MidfieldRating, "#22B8CF");
        AddBar(state.T("Défense", "Defense"), lineup.DefenseRating, "#22C55E");
        AddBar(state.T("Chimie", "Chemistry"), lineup.Chemistry, "#A78BFA");
        right.Children.Add(V.Card(state, ratCard));

        var altStack = new StackPanel();
        var ah = new TextBlock { Text = state.T("Meilleures Formations Alternatives", "Top Alternative Formations"), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        ah.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        altStack.Children.Add(ah);
        foreach (var alt in lineup.Alternatives)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), Cursor = Cursors.Hand };
            var p = V.Pill($"{alt.Rating:0.0}", alt.Formation == formation ? "gold" : "teal");
            DockPanel.SetDock(p, Dock.Right);
            var t = new TextBlock { Text = alt.Formation, FontWeight = FontWeights.Bold }; t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            row.Children.Add(p); row.Children.Add(t);
            row.MouseLeftButtonUp += (_, _) => { formation = alt.Formation; lineup = repo.Optimizer.OptimizeSquad(ToInputs(), formation); slots = lineup.Assignments.ToList(); Rebuild(); };
            altStack.Children.Add(row);
        }
        right.Children.Add(V.Card(state, altStack));

        Grid.SetColumn(right, 2); g.Children.Add(right);
        return g;
    }

    private void OnSlotClicked(int idx)
    {
        if (selectedSlotIdx is null) { selectedSlotIdx = idx; Rebuild(); return; }
        if (selectedSlotIdx == idx) { selectedSlotIdx = null; Rebuild(); return; }
        var a = slots[selectedSlotIdx.Value];
        var b = slots[idx];
        slots[selectedSlotIdx.Value] = a with { Player = b.Player, EffectiveRating = b.Player is null ? 50 : Math.Round(FormationOptimizer.SlotScore(b.Player, a.TargetPosition), 1) };
        slots[idx] = b with { Player = a.Player, EffectiveRating = a.Player is null ? 50 : Math.Round(FormationOptimizer.SlotScore(a.Player, b.TargetPosition), 1) };
        selectedSlotIdx = null;
        Rebuild();
    }

    private void RunSim()
    {
        var home = new ArenaTeam("NextStar XI", (int)lineup.AttackRating, (int)lineup.MidfieldRating, (int)lineup.DefenseRating, (int)lineup.Chemistry);
        var away = new ArenaTeam("European All-Stars", awayStrength, awayStrength, awayStrength - 2, 76);
        simResult = repo.Simulator.SimulateDetailed(home, away, new TacticalInstructions(pressing, blockHeight, tempo, TacticalStyle.Balanced), formation, simSeed, 500);
    }

    private UIElement BuildSimTab()
    {
        if (simResult is null) RunSim();
        var mc = simResult!.MonteCarlo;
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.95, GridUnitType.Star) });

        var left = new StackPanel();
        var scoreBox = new Border
        {
            CornerRadius = new CornerRadius(14), Padding = new Thickness(18), Margin = new Thickness(0, 0, 0, 14),
            Background = new LinearGradientBrush(Color.FromRgb(7, 21, 41), Color.FromRgb(18, 54, 88), 0),
            BorderBrush = V.Hex("#E5B95C"), BorderThickness = new Thickness(1.5)
        };
        var sbStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        sbStack.Children.Add(new TextBlock { Text = $"SIMULATION DÉTERMINISTE · GRAINE {simSeed} · xG {simResult.HomeXg:0.00} - {simResult.AwayXg:0.00}", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = V.Hex("#8FC6D8"), HorizontalAlignment = HorizontalAlignment.Center });
        sbStack.Children.Add(new TextBlock { Text = $"NextStar XI   {simResult.Match.HomeGoals}  —  {simResult.Match.AwayGoals}   European All-Stars", FontSize = 26, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#E5B95C"), Margin = new Thickness(0, 6, 0, 4), HorizontalAlignment = HorizontalAlignment.Center });
        sbStack.Children.Add(new TextBlock { Text = $"Possession {simResult.Match.Possession}% · Tirs {simResult.Match.Shots} ({simResult.HomeShotsOnTarget} cadrés) · Précision Passes {simResult.PassAccuracy}%", FontSize = 12, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
        scoreBox.Child = sbStack;
        left.Children.Add(scoreBox);

        // Monte Carlo 500x Card
        var mcStack = new StackPanel();
        var mch = new TextBlock { Text = $"📊 Monte-Carlo ({mc.Simulations} simulations) — {(state.IsEn ? mc.DisclaimerEn : mc.DisclaimerFr)}", FontSize = 13.5, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        mch.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        mcStack.Children.Add(mch);
        void McBar(string lbl, double pct, string hex)
        {
            var r = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(55) });
            var l = new TextBlock { Text = lbl }; l.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            var pb = new ProgressBar { Value = pct, Maximum = 100, Height = 9, Foreground = V.Hex(hex), Margin = new Thickness(6, 0, 6, 0) };
            pb.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
            var v = new TextBlock { Text = $"{pct:0.0}%", FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right, Foreground = V.Hex(hex) };
            Grid.SetColumn(l, 0); Grid.SetColumn(pb, 1); Grid.SetColumn(v, 2);
            r.Children.Add(l); r.Children.Add(pb); r.Children.Add(v);
            mcStack.Children.Add(r);
        }
        McBar(state.T("Victoire NextStar XI", "NextStar XI Win"), mc.HomeWinPct, "#22C55E");
        McBar(state.T("Match nul", "Draw"), mc.DrawPct, "#E5B95C");
        McBar(state.T("Victoire adversaire", "Opponent Win"), mc.AwayWinPct, "#A78BFA");

        var topSc = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var ts in mc.TopScores) { var pl = V.Pill($"{ts.Score} ({ts.ProbabilityPct:0.0}%)", "teal"); pl.Margin = new Thickness(0, 0, 8, 6); topSc.Children.Add(pl); }
        mcStack.Children.Add(topSc);
        left.Children.Add(V.Card(state, mcStack));

        // Tactical sliders & Re-run
        var ctrl = new StackPanel();
        var slOpp = new Slider { Minimum = 60, Maximum = 94, Value = awayStrength, IsSnapToTickEnabled = true, TickFrequency = 1 };
        var slPress = new Slider { Minimum = 20, Maximum = 95, Value = pressing, IsSnapToTickEnabled = true, TickFrequency = 1 };
        var slBlock = new Slider { Minimum = 20, Maximum = 90, Value = blockHeight, IsSnapToTickEnabled = true, TickFrequency = 1 };
        ctrl.Children.Add(V.LabeledField($"{state.T("Niveau Adversaire", "Opponent Rating")}: {awayStrength}", slOpp));
        ctrl.Children.Add(V.LabeledField($"Pressing: {pressing}%", slPress));
        ctrl.Children.Add(V.LabeledField($"{state.T("Hauteur Bloc", "Block Height")}: {blockHeight}%", slBlock));
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
        btnRow.Children.Add(V.ActionButton("▶ " + state.T("Relancer (même graine)", "Re-run (Same Seed)"), "primary", (_, _) => { awayStrength = (int)slOpp.Value; pressing = (int)slPress.Value; blockHeight = (int)slBlock.Value; RunSim(); Rebuild(); }));
        btnRow.Children.Add(V.ActionButton("🎲 " + state.T("Nouvelle graine", "New Seed"), "gold", (_, _) => { simSeed = Random.Shared.Next(100, 9999); awayStrength = (int)slOpp.Value; pressing = (int)slPress.Value; blockHeight = (int)slBlock.Value; RunSim(); Rebuild(); }));
        ctrl.Children.Add(btnRow);
        left.Children.Add(V.Card(state, ctrl));
        Grid.SetColumn(left, 0); g.Children.Add(left);

        // Right: Tactical Advice + Match Feed
        var right = new StackPanel();
        var advStack = new StackPanel();
        var ah = new TextBlock { Text = "⚡ " + state.T("Conseils Tactiques Explicables", "Explainable Tactical Advice"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        ah.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        advStack.Children.Add(ah);
        foreach (var adv in mc.Advice)
        {
            var ab = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(11), Margin = new Thickness(0, 0, 0, 8), BorderThickness = new Thickness(3, 0, 0, 0), BorderBrush = V.Hex("#E5B95C") };
            ab.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            var sp = new StackPanel();
            var tt = new TextBlock { Text = state.IsEn ? adv.TitleEn : adv.TitleFr, FontWeight = FontWeights.Bold }; tt.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
            var ex = new TextBlock { Text = state.IsEn ? adv.ExplanationEn : adv.ExplanationFr, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 8) }; ex.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            sp.Children.Add(tt); sp.Children.Add(ex);
            sp.Children.Add(V.ActionButton("⚡ " + state.T("Appliquer et relancer", "Apply & Re-run"), "primary", (_, _) =>
            {
                pressing = adv.RecommendedPressing; blockHeight = adv.RecommendedBlockHeight; tempo = adv.RecommendedTempo; formation = adv.RecommendedFormation;
                lineup = repo.Optimizer.OptimizeSquad(ToInputs(), formation); slots = lineup.Assignments.ToList();
                RunSim(); Rebuild();
                state.ShowToast(state.T("Conseil appliqué", "Advice Applied"), $"{formation} · Press {pressing}%");
            }));
            ab.Child = sp; advStack.Children.Add(ab);
        }
        right.Children.Add(V.Card(state, advStack));

        var evStack = new StackPanel();
        var eh = new TextBlock { Text = "📋 " + state.T("Flux du Match", "Match Events Feed"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        eh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        evStack.Children.Add(eh);
        foreach (var ev in simResult.Match.Events.OrderByDescending(x => x.Minute).Take(9))
        {
            var t = new TextBlock { Text = $"{ev.Minute}'  [{ev.Type}] {ev.Team} — {ev.Description}", FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) };
            t.Foreground = ev.Type == "But" ? V.Hex("#E5B95C") : state.Brush("FgPrimary");
            evStack.Children.Add(t);
        }
        right.Children.Add(V.Card(state, evStack));
        Grid.SetColumn(right, 2); g.Children.Add(right);
        return g;
    }

    // =========================================================================
    // NATIVE 60 FPS PLAYABLE FIFA-STYLE MATCH (WPF CompositionTarget.Rendering)
    // =========================================================================
    private UIElement BuildPlayTab()
    {
        var sp = new StackPanel();
        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var kickBtn = V.ActionButton("▶ " + state.T("Coup d'envoi (60 FPS) !", "Kick Off (60 FPS)!"), "gold", (_, _) => StartGameLoop());
        var stopBtn = V.ActionButton("⏹ Stop", "outline", (_, _) => StopGameLoop());
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(kickBtn); btns.Children.Add(stopBtn);
        DockPanel.SetDock(btns, Dock.Right);

        hudScoreTxt = new TextBlock { Text = "NextStar XI  0 — 0  All-Stars  (0')", FontSize = 20, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#E5B95C") };
        hudInfoTxt = new TextBlock { Text = state.T("Clavier : ZQSD / WASD / Flèches = Bouger · Espace = Passe · X = Tir · E = Tacle · R = Changer de joueur", "Keys: WASD / Arrows = Move · Space = Pass · X = Shoot · E = Tackle · R = Switch Player"), FontSize = 11.5 };
        hudInfoTxt.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        var hudStack = new StackPanel(); hudStack.Children.Add(hudScoreTxt); hudStack.Children.Add(hudInfoTxt);
        topBar.Children.Add(btns); topBar.Children.Add(hudStack);
        sp.Children.Add(V.Card(state, topBar, new Thickness(14)));

        gameCanvas = new Canvas { Width = 860, Height = 480, Background = V.Hex("#11694B"), Focusable = true, ClipToBounds = true };
        gameCanvas.KeyDown += OnGameKeyDown;
        gameCanvas.KeyUp += (_, e) => pressedKeys.Remove(e.Key);

        var wrap = new Border { CornerRadius = new CornerRadius(14), BorderBrush = V.Hex("#E5B95C"), BorderThickness = new Thickness(2), Child = gameCanvas, HorizontalAlignment = HorizontalAlignment.Left };
        sp.Children.Add(wrap);

        // Quick Mouse Action Buttons below pitch
        var pad = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        pad.Children.Add(V.ActionButton("⚡ " + state.T("PASSE (Espace)", "PASS (Space)"), "primary", (_, _) => TriggerGameAction("pass")));
        pad.Children.Add(V.ActionButton("🔥 " + state.T("TIR (X)", "SHOOT (X)"), "gold", (_, _) => TriggerGameAction("shoot")));
        pad.Children.Add(V.ActionButton("🛡 " + state.T("TACLE (E)", "TACKLE (E)"), "outline", (_, _) => TriggerGameAction("tackle")));
        pad.Children.Add(V.ActionButton("⇄ " + state.T("CHANGER (R)", "SWITCH (R)"), "outline", (_, _) => TriggerGameAction("switch")));
        sp.Children.Add(pad);

        InitActors();
        RenderGameFrame();
        return sp;
    }

    private void InitActors()
    {
        homeActors.Clear(); awayActors.Clear();
        (double X, double Y)[] pos = [(60, 240), (180, 80), (165, 190), (165, 290), (180, 400), (310, 240), (390, 140), (390, 340), (540, 100), (580, 240), (540, 380)];
        for (int i = 0; i < 11; i++)
        {
            var src = i < slots.Count ? slots[i].Player : null;
            homeActors.Add(new PitchActor { Name = src?.Name.Split(' ').LastOrDefault() ?? $"NS{i + 1}", Num = src?.ShirtNumber ?? (i + 1), IsGk = i == 0, X = pos[i].X, Y = pos[i].Y, BaseX = pos[i].X, BaseY = pos[i].Y, Speed = src?.Speed ?? 82, Passing = src?.Passing ?? 82, Shooting = src?.Shooting ?? 84, Kit = src?.JerseyPrimary ?? "#0B1F3A" });
            awayActors.Add(new PitchActor { Name = $"Opp{i + 1}", Num = i + 1, IsGk = i == 0, X = 860 - pos[i].X, Y = pos[i].Y, BaseX = 860 - pos[i].X, BaseY = pos[i].Y, Speed = 76, Passing = 76, Shooting = 75, Kit = "#991B1B" });
        }
        ballX = 430; ballY = 240; ballVx = 0; ballVy = 0; ballOwnerHome = 9; ballOwnerAway = null; ctrlIdx = 9;
    }

    private void StartGameLoop()
    {
        InitActors();
        homeGoals = 0; awayGoals = 0; matchClock = 0;
        lastTick = DateTime.UtcNow;
        if (!gameRunning)
        {
            gameRunning = true;
            if (gameTimer is null)
            {
                gameTimer = new DispatcherTimer(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(33) // Eco-CPU 30 FPS cap (zero CPU heat)
                };
                gameTimer.Tick += OnGameRenderTick;
            }
            gameTimer.Start();
        }
        gameCanvas?.Focus();
        Keyboard.Focus(gameCanvas);
    }

    private void StopGameLoop()
    {
        gameRunning = false;
        gameTimer?.Stop();
    }

    private void OnGameKeyDown(object sender, KeyEventArgs e)
    {
        if (!gameRunning) return;
        pressedKeys.Add(e.Key);
        if (e.Key == Key.Space) { e.Handled = true; TriggerGameAction("pass"); }
        else if (e.Key == Key.X) TriggerGameAction("shoot");
        else if (e.Key == Key.E) TriggerGameAction("tackle");
        else if (e.Key == Key.R) TriggerGameAction("switch");
    }

    private void TriggerGameAction(string act)
    {
        if (!gameRunning || homeActors.Count == 0) return;
        var ctrl = homeActors[ctrlIdx];
        if (act == "switch")
        {
            ctrlIdx = Enumerable.Range(0, homeActors.Count).OrderBy(i => Distance(homeActors[i].X - ballX, homeActors[i].Y - ballY)).First();
            return;
        }
        if (act == "tackle" && ballOwnerAway.HasValue)
        {
            var opp = awayActors[ballOwnerAway.Value];
            if (Distance(ctrl.X - opp.X, ctrl.Y - opp.Y) < 46) { ballOwnerAway = null; ballOwnerHome = ctrlIdx; }
            return;
        }
        if (ballOwnerHome != ctrlIdx) return;

        if (act == "pass")
        {
            var targetIdx = Enumerable.Range(0, homeActors.Count).Where(i => i != ctrlIdx).OrderByDescending(i => (homeActors[i].X - ctrl.X) - Distance(homeActors[i].X - ctrl.X, homeActors[i].Y - ctrl.Y) * 0.45).First();
            var t = homeActors[targetIdx];
            var ang = Math.Atan2(t.Y - ctrl.Y, t.X - ctrl.X);
            ballOwnerHome = null; ballVx = Math.Cos(ang) * 420; ballVy = Math.Sin(ang) * 420;
            ctrlIdx = targetIdx;
        }
        else if (act == "shoot")
        {
            var ang = Math.Atan2(240 + (rng.NextDouble() - 0.5) * 70 - ctrl.Y, 850 - ctrl.X);
            ballOwnerHome = null; ballVx = Math.Cos(ang) * 560; ballVy = Math.Sin(ang) * 560;
        }
    }

    private static double Distance(double x, double y) => Math.Sqrt(x * x + y * y);

    private void OnGameRenderTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Min(0.05, (now - lastTick).TotalSeconds);
        lastTick = now;
        matchClock += dt;

        // Controlled player movement
        var ctrl = homeActors[ctrlIdx];
        double mx = 0, my = 0;
        if (pressedKeys.Contains(Key.W) || pressedKeys.Contains(Key.Z) || pressedKeys.Contains(Key.Up)) my -= 1;
        if (pressedKeys.Contains(Key.S) || pressedKeys.Contains(Key.Down)) my += 1;
        if (pressedKeys.Contains(Key.A) || pressedKeys.Contains(Key.Q) || pressedKeys.Contains(Key.Left)) mx -= 1;
        if (pressedKeys.Contains(Key.D) || pressedKeys.Contains(Key.Right)) mx += 1;
        var len = Math.Sqrt(mx * mx + my * my);
        if (len > 0.1)
        {
            var spd = (130 + ctrl.Speed * 1.4) * (pressedKeys.Contains(Key.LeftShift) ? 1.3 : 1.0);
            ctrl.X = Math.Clamp(ctrl.X + mx / len * spd * dt, 26, 834);
            ctrl.Y = Math.Clamp(ctrl.Y + my / len * spd * dt, 24, 456);
        }

        // Teammate & Opponent AI
        for (int i = 0; i < homeActors.Count; i++)
        {
            if (i == ctrlIdx) continue;
            var p = homeActors[i];
            double tx = p.IsGk ? p.BaseX : Math.Clamp(p.BaseX + (ballX - 430) * 0.42, 48, 810);
            double ty = p.IsGk ? Math.Clamp(ballY, 190, 290) : Math.Clamp(p.BaseY + (ballY - 240) * 0.35, 36, 444);
            p.X += (tx - p.X) * Math.Min(1, dt * 2.5); p.Y += (ty - p.Y) * Math.Min(1, dt * 2.5);
        }

        int chaser = Enumerable.Range(1, awayActors.Count - 1).OrderBy(i => Distance(awayActors[i].X - ballX, awayActors[i].Y - ballY)).First();
        for (int i = 0; i < awayActors.Count; i++)
        {
            var p = awayActors[i];
            double tx = ballOwnerAway == i ? 40 : i == chaser ? ballX : (p.IsGk ? p.BaseX : Math.Clamp(p.BaseX + (ballX - 430) * 0.38, 48, 812));
            double ty = ballOwnerAway == i ? 240 : i == chaser ? ballY : (p.IsGk ? Math.Clamp(ballY, 190, 290) : Math.Clamp(p.BaseY + (ballY - 240) * 0.35, 36, 444));
            var d = Distance(tx - p.X, ty - p.Y);
            if (d > 2) { var sp = i == chaser ? 155 : 110; p.X += (tx - p.X) / d * Math.Min(d, sp * dt); p.Y += (ty - p.Y) / d * Math.Min(d, sp * dt); }
            if (ballOwnerAway == i && p.X < 210 && rng.NextDouble() < dt * 1.8)
            {
                var ang = Math.Atan2(240 + (rng.NextDouble() - 0.5) * 90 - p.Y, 14 - p.X);
                ballOwnerAway = null; ballVx = Math.Cos(ang) * 440; ballVy = Math.Sin(ang) * 440;
            }
        }

        // Ball Physics & Goals
        if (ballOwnerHome.HasValue)
        {
            var o = homeActors[ballOwnerHome.Value]; ballX = o.X + 14; ballY = o.Y;
            for (int i = 0; i < awayActors.Count; i++)
                if (Distance(awayActors[i].X - o.X, awayActors[i].Y - o.Y) < 17 && rng.NextDouble() < 0.08) { ballOwnerHome = null; ballOwnerAway = i; break; }
        }
        else if (ballOwnerAway.HasValue)
        {
            var o = awayActors[ballOwnerAway.Value]; ballX = o.X - 14; ballY = o.Y;
            for (int i = 0; i < homeActors.Count; i++)
                if (Distance(homeActors[i].X - o.X, homeActors[i].Y - o.Y) < 18 && rng.NextDouble() < 0.1) { ballOwnerAway = null; ballOwnerHome = i; ctrlIdx = i; break; }
        }
        else
        {
            ballX += ballVx * dt; ballY += ballVy * dt; ballVx *= 0.97; ballVy *= 0.97;
            if (ballY < 20 || ballY > 460) { ballVy *= -0.75; ballY = Math.Clamp(ballY, 20, 460); }
            bool inGoalY = ballY > 192 && ballY < 288;
            if (inGoalY && ballX > 844) { homeGoals++; state.ShowToast("⚽ BUT NEXTSTAR XI !", $"{homeGoals} — {awayGoals}"); InitActors(); }
            else if (inGoalY && ballX < 16) { awayGoals++; state.ShowToast("⚽ BUT ADVERSAIRE !", $"{homeGoals} — {awayGoals}", "warning"); InitActors(); }
            else if (ballX < 20 || ballX > 840) { ballVx *= -0.75; ballX = Math.Clamp(ballX, 20, 840); }

            for (int i = 0; i < homeActors.Count; i++) if (Distance(homeActors[i].X - ballX, homeActors[i].Y - ballY) < 16) { ballOwnerHome = i; ctrlIdx = i; break; }
            if (!ballOwnerHome.HasValue)
                for (int i = 0; i < awayActors.Count; i++) if (Distance(awayActors[i].X - ballX, awayActors[i].Y - ballY) < 16) { ballOwnerAway = i; break; }
        }

        int min = Math.Min(90, (int)matchClock);
        if (hudScoreTxt is not null) hudScoreTxt.Text = $"NextStar XI  {homeGoals} — {awayGoals}  All-Stars  ({min}') · ★ {ctrl.Name}";
        RenderGameFrame();

        if (matchClock >= 90)
        {
            StopGameLoop();
            state.ShowToast("🏁 " + state.T("Fin du match !", "Full Time!"), $"NextStar XI {homeGoals} — {awayGoals} All-Stars");
        }
    }

    private void RenderGameFrame()
    {
        if (gameCanvas is null) return;
        gameCanvas.Children.Clear();
        // Pitch lines
        gameCanvas.Children.Add(new Rectangle { Width = 820, Height = 440, Stroke = V.Hex("#FFFFFF88"), StrokeThickness = 2, Margin = new Thickness(20) });
        gameCanvas.Children.Add(new Line { X1 = 430, X2 = 430, Y1 = 20, Y2 = 460, Stroke = V.Hex("#FFFFFF88"), StrokeThickness = 2 });
        var c = new Ellipse { Width = 110, Height = 110, Stroke = V.Hex("#FFFFFF88"), StrokeThickness = 2 };
        Canvas.SetLeft(c, 375); Canvas.SetTop(c, 185); gameCanvas.Children.Add(c);
        // Goals
        var gL = new Rectangle { Width = 16, Height = 96, Fill = V.Hex("#FFFFFF33"), Stroke = Brushes.White, StrokeThickness = 1.5 };
        Canvas.SetLeft(gL, 4); Canvas.SetTop(gL, 192); gameCanvas.Children.Add(gL);
        var gR = new Rectangle { Width = 16, Height = 96, Fill = V.Hex("#FFFFFF33"), Stroke = Brushes.White, StrokeThickness = 1.5 };
        Canvas.SetLeft(gR, 840); Canvas.SetTop(gR, 192); gameCanvas.Children.Add(gR);

        void DrawActor(PitchActor a, bool isCtrl)
        {
            if (isCtrl)
            {
                var halo = new Ellipse { Width = 32, Height = 32, Stroke = V.Hex("#E5B95C"), StrokeThickness = 3 };
                Canvas.SetLeft(halo, a.X - 16); Canvas.SetTop(halo, a.Y - 16); gameCanvas.Children.Add(halo);
            }
            var dot = new Ellipse { Width = 22, Height = 22, Fill = V.Hex(a.IsGk ? "#E5B95C" : a.Kit), Stroke = Brushes.White, StrokeThickness = 1.5 };
            Canvas.SetLeft(dot, a.X - 11); Canvas.SetTop(dot, a.Y - 11); gameCanvas.Children.Add(dot);
            var num = new TextBlock { Text = a.Num.ToString(), Foreground = Brushes.White, FontSize = 9.5, FontWeight = FontWeights.Bold };
            Canvas.SetLeft(num, a.X - 5); Canvas.SetTop(num, a.Y - 7); gameCanvas.Children.Add(num);
        }

        for (int i = 0; i < homeActors.Count; i++) DrawActor(homeActors[i], i == ctrlIdx);
        foreach (var a in awayActors) DrawActor(a, false);

        var b = new Ellipse { Width = 12, Height = 12, Fill = Brushes.White, Stroke = V.Hex("#0B1F3A"), StrokeThickness = 1.5 };
        Canvas.SetLeft(b, ballX - 6); Canvas.SetTop(b, ballY - 6); gameCanvas.Children.Add(b);
    }

    // =========================================================================
    // COACHING ACADEMY TAB
    // =========================================================================
    private UIElement BuildCoachingTab()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.85, GridUnitType.Star) });

        var left = new StackPanel();
        foreach (var sc in CoachingAcademyEngine.Scenarios)
        {
            var btn = V.ActionButton($"{sc.StartMinute}' · {(state.IsEn ? sc.TitleEn : sc.TitleFr)} ({sc.Difficulty})", selectedScenario.Id == sc.Id ? "gold" : "outline", (_, _) => { selectedScenario = sc; coachEval = null; Rebuild(); });
            btn.HorizontalContentAlignment = HorizontalAlignment.Left;
            btn.Margin = new Thickness(0, 0, 0, 8);
            left.Children.Add(btn);
        }
        var sit = new TextBlock { Text = state.IsEn ? selectedScenario.SituationEn : selectedScenario.SituationFr, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 12), FontSize = 12.5 };
        sit.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
        left.Children.Add(sit);

        var cForm = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        foreach (var f in FormationOptimizer.Formations.Keys) cForm.Items.Add(f);
        cForm.SelectedItem = "4-2-3-1";
        var cSub = new ComboBox { Padding = new Thickness(8, 6, 8, 6) };
        cSub.Items.Add(new ComboBoxItem { Content = state.T("Défenseur frais", "Fresh defender"), Tag = "DEF_FRESH" });
        cSub.Items.Add(new ComboBoxItem { Content = state.T("Milieu récupérateur", "Fresh ball-winner"), Tag = "MID_FRESH" });
        cSub.Items.Add(new ComboBoxItem { Content = state.T("Ailier explosif", "Pacey winger"), Tag = "WINGER_PACE" });
        cSub.Items.Add(new ComboBoxItem { Content = state.T("Attaquant de pointe", "Fresh striker"), Tag = "ATK_FRESH" });
        cSub.SelectedIndex = 1;
        var slB = new Slider { Minimum = 25, Maximum = 85, Value = 48, IsSnapToTickEnabled = true, TickFrequency = 1 };
        left.Children.Add(V.LabeledField(state.T("Formation", "Formation"), cForm));
        left.Children.Add(V.LabeledField(state.T("Hauteur bloc", "Block Height"), slB));
        left.Children.Add(V.LabeledField(state.T("Remplacement clé", "Key Sub"), cSub));
        left.Children.Add(V.ActionButton("✦ " + state.T("Évaluer ma décision (40 graines)", "Evaluate Decision (40 Seeds)"), "primary", (_, _) =>
        {
            var subTag = (cSub.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "MID_FRESH";
            coachEval = repo.EvaluateAndRecordCoaching(new CoachingDecision(selectedScenario.Id, cForm.SelectedItem?.ToString() ?? "4-2-3-1", new TacticalInstructions(55, (int)slB.Value, 58, TacticalStyle.Balanced), subTag, 16), state.UserName);
            state.ShowToast($"CoachScore {coachEval.CoachScore}/100", $"🏅 {coachEval.Badge}");
            Rebuild();
        }));
        var leftCard = V.Card(state, left); Grid.SetColumn(leftCard, 0); g.Children.Add(leftCard);

        var right = new StackPanel();
        if (coachEval is not null)
        {
            var res = new StackPanel();
            res.Children.Add(new TextBlock { Text = $"🏅 {coachEval.CoachScore} / 100 · {coachEval.Badge}", FontSize = 20, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#E5B95C") });
            res.Children.Add(new TextBlock { Text = $"{state.T("Réussite", "Success")}: {coachEval.WinOrObjectiveRatePct:0.0}% (Δ {(coachEval.ImpactDeltaPct >= 0 ? "+" : "")}{coachEval.ImpactDeltaPct:0.0}%)", FontSize = 13, Foreground = V.Hex("#22C55E"), Margin = new Thickness(0, 6, 0, 6) });
            var fb = new TextBlock { Text = state.IsEn ? coachEval.FeedbackEn : coachEval.FeedbackFr, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            fb.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
            res.Children.Add(fb);
            right.Children.Add(V.Card(state, res));
        }

        var hist = new StackPanel();
        var hh = new TextBlock { Text = "📋 " + state.T("Historique de Coaching", "Coaching History"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) };
        hh.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        hist.Children.Add(hh);
        foreach (var h in repo.GetCoachHistory().Take(6))
        {
            var t = new TextBlock { Text = $"• {h.Score}/100 ({h.BadgeEarned}) — {h.ScenarioTitle}", FontSize = 11.5, Margin = new Thickness(0, 3, 0, 3), TextWrapping = TextWrapping.Wrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
            hist.Children.Add(t);
        }
        right.Children.Add(V.Card(state, hist));
        Grid.SetColumn(right, 2); g.Children.Add(right);
        return g;
    }
}
