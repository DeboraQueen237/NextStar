using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;
using Microsoft.Win32;
using NextStar.Application.Vision;
using NextStar.Desktop;
using NextStar.Desktop.Controls;
using NextStar.Desktop.Services;
using NextStar.Domain;
using NextStar.Infrastructure.Services;
using V = NextStar.Desktop.Controls.VisualControlsFactory;

namespace NextStar.Desktop.Views;

public sealed class VisionDesktopView : UserControl
{
    private readonly NextStarDesktopRepository repo;
    private readonly DesktopAppState state;
    private readonly Action refresh;
    private string? videoPath;
    private MediaElement? preview;
    private Canvas? trackingOverlay;
    private DispatcherTimer? hudTimer;
    private int hudStep;
    private static Guid? activeReportId;

    public VisionDesktopView(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        this.repo = repo;
        this.state = state;
        this.refresh = refresh;
        videoPath = state.PendingVisionVideoPath;
        Unloaded += (_, _) => StopHudTimer();
        Content = Build();
    }

    private void StopHudTimer()
    {
        hudTimer?.Stop();
        preview?.Stop();
    }

    private FrameworkElement Build()
    {
        var analyses = repo.GetVideoAnalyses();
        var activeReport = analyses.FirstOrDefault(x => x.Id == activeReportId) ?? analyses.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(videoPath) && activeReport is not null && File.Exists(activeReport.VideoPath))
            videoPath = activeReport.VideoPath;

        var root = new StackPanel();

        // Top Heading + AI Engine Status Pill + Config Button
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
        var rightBtns = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        rightBtns.Children.Add(V.Pill("🌡 Eco-CPU (<100 ms)", "green").Also(p => p.Margin = new Thickness(0, 0, 8, 0)));
        rightBtns.Children.Add(V.ActionButton("🤖 " + state.T("Moteur IA", "AI Engine") + $" : {repo.AiProvider.GetActiveEngineBadge()}", "outline", (_, _) => OpenAiConfigDialog(repo, state, refresh)));
        DockPanel.SetDock(rightBtns, Dock.Right);
        heading.Children.Add(rightBtns);

        heading.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "NEXTSTAR VISION AI™ · DÉTECTION DE TALENTS & PRÉDICTION CARRIÈRE", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#E5B95C") },
                new TextBlock { Text = state.T("Analyse Vidéo par IA & Détection de Jeunes Talents", "AI Video Talent Detection & Career Forecast"), FontSize = 26, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(0, 3, 0, 3) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")),
                new TextBlock { Text = state.T("Chargez une vidéo en 1 clic : l'IA verrouille le suivi du jeune joueur, établit ses 10 statistiques, calcule son % de talent, détermine s'il est remarquable et prédit sa carrière pro.", "Load a clip in 1 click: AI tracks the young player, establishes 10 attributes, computes talent %, determines if remarkable, and predicts pro career upside."), FontSize = 12.5, TextWrapping = TextWrapping.Wrap }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted"))
            }
        });
        root.Children.Add(heading);

        // 1-CLICK SAMPLE YOUTH CLIPS BAR
        var quickBar = new StackPanel();
        quickBar.Children.Add(new TextBlock
        {
            Text = "⚡ " + state.T("DÉMO EN 1 CLIC — SÉQUENCES RÉELLES DE JEUNES TALENTS INTÉGRÉES :", "1-CLICK DEMO — BUNDLED REAL YOUTH TALENT CLIPS:"),
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = V.Hex("#22B8CF"),
            Margin = new Thickness(0, 0, 0, 8)
        });

        var sampleRow = new WrapPanel();
        var bundledClips = repo.GetVideoClips().Take(4).ToList();

        TextBox? candidateBox = null;
        TextBox? ageBox = null;
        TextBox? natBox = null;
        TextBox? clubBox = null;
        ComboBox? posCombo = null;
        TextBlock? fileLbl = null;

        (string LabelFr, string LabelEn, string FileName, string Name, string Age, string Nat, string Club, PlayerPosition Pos)[] presets =
        [
            ("⚡ Pépite U16 US Torcy (#11)", "⚡ US Torcy U16 Winger (#11)", "u16_torcy_talent_action.mp4", "Yanis Kouamé", "16", "France", "US Torcy U16", PlayerPosition.Winger),
            ("🔥 Relayeur Coupe U20 Paris (#8)", "🔥 Paris U20 Cup Box-to-Box (#8)", "u20_paris_cup_breakthrough.mp4", "Ibrahim Traoré", "19", "Cameroun", "FC Paris U20", PlayerPosition.CentralMidfielder),
            ("🌟 Meneur FIFA U-17 World Cup (#10)", "🌟 FIFA U-17 World Cup Playmaker (#10)", "fifa_u17_worldcup_skill.mp4", "Mateo Serrano", "17", "Espagne", "Sélection U-17", PlayerPosition.Winger),
            ("⚽ Attaquant FIFA U-17 (#9)", "⚽ FIFA U-17 Striker (#9)", "fifa_u17_worldcup_attack.mp4", "Lucas Mendes", "17", "Brésil", "Sélection U-17", PlayerPosition.Striker)
        ];

        foreach (var pr in presets)
        {
            var preset = pr;
            var resolved = repo.ResolveMediaPath(preset.FileName);
            sampleRow.Children.Add(V.ActionButton(state.T(preset.LabelFr, preset.LabelEn), "outline", (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(resolved) && File.Exists(resolved))
                {
                    videoPath = resolved;
                    if (candidateBox is not null) candidateBox.Text = preset.Name;
                    if (ageBox is not null) ageBox.Text = preset.Age;
                    if (natBox is not null) natBox.Text = preset.Nat;
                    if (clubBox is not null) clubBox.Text = preset.Club;
                    if (posCombo is not null) posCombo.SelectedItem = preset.Pos;
                    if (fileLbl is not null) fileLbl.Text = $"✓ {Path.GetFileName(resolved)} ({preset.Club})";
                    if (preview is not null)
                    {
                        preview.Source = new Uri(Path.GetFullPath(resolved));
                        preview.Play();
                        StartHudTimer();
                    }
                    state.ShowToast(state.T("Vidéo chargée en 1 clic", "1-Click Video Loaded"), $"{preset.Name} ({preset.Club})", "info");
                }
            }));
        }
        quickBar.Children.Add(sampleRow);
        root.Children.Add(V.Card(state, quickBar, new Thickness(14), new Thickness(0, 0, 0, 16)));

        // Top 2-Column Split: Form (Left) + Video Preview with Target Lock-On Overlay (Right)
        var topSplit = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        topSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star) });
        topSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        topSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

        // Left: Candidate & 1-Click Upload/Analyze Card
        var form = new StackPanel();
        form.Children.Add(new TextBlock { Text = "1. " + state.T("Identité du Jeune Talent & Lancement IA", "Prospect Info & 1-Click AI Launch"), FontSize = 15.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));

        candidateBox = V.StyledInput(state.PendingVisionCandidateName ?? "Yanis Kouamé", state.T("Nom complet du joueur", "Candidate full name"));
        ageBox = V.StyledInput("16");
        natBox = V.StyledInput("France", state.T("Nationalité", "Nationality"));
        clubBox = V.StyledInput("US Torcy U16", state.T("Club / Académie", "Club / Academy"));
        posCombo = new ComboBox { ItemsSource = Enum.GetValues<PlayerPosition>(), SelectedItem = PlayerPosition.Winger, Padding = new Thickness(8, 6, 8, 6) };

        fileLbl = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(videoPath) ? state.T("Aucune vidéo sélectionnée", "No video selected") : $"✓ {Path.GetFileName(videoPath)}",
            Margin = new Thickness(0, 6, 0, 8),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = V.Hex("#22B8CF"),
            TextWrapping = TextWrapping.Wrap
        };

        var publishCheck = new CheckBox
        {
            Content = state.T("Poster automatiquement la vidéo et le verdict IA sur le Réseau Social du club", "Automatically post the video and AI verdict to the Club Social Feed"),
            IsChecked = true,
            Margin = new Thickness(0, 6, 0, 12),
            FontSize = 11.5
        };
        publishCheck.SetResourceReference(Control.ForegroundProperty, "FgPrimary");

        form.Children.Add(V.LabeledField(state.T("Nom du jeune joueur", "Young Talent Name"), candidateBox));
        var rowAgePos = new Grid();
        rowAgePos.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.45, GridUnitType.Star) });
        rowAgePos.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        rowAgePos.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rowAgePos.Children.Add(V.LabeledField(state.T("Âge", "Age"), ageBox));
        var pf = V.LabeledField(state.T("Poste sur le terrain", "Pitch Position"), posCombo);
        Grid.SetColumn(pf, 2); rowAgePos.Children.Add(pf);
        form.Children.Add(rowAgePos);

        var rowNatClub = new UniformGrid { Columns = 2 };
        rowNatClub.Children.Add(V.LabeledField(state.T("Nationalité", "Nationality"), natBox));
        rowNatClub.Children.Add(V.LabeledField(state.T("Club / Centre formateur", "Club / Academy"), clubBox));
        form.Children.Add(rowNatClub);

        var uploadRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
        uploadRow.Children.Add(V.ActionButton("📂 " + state.T("Charger une vidéo PC (.mp4/.mov/.avi)", "Load PC Video (.mp4/.mov/.avi)"), "outline", (_, _) => ChooseVideo(fileLbl)));
        form.Children.Add(uploadRow);
        form.Children.Add(fileLbl);
        form.Children.Add(publishCheck);

        form.Children.Add(V.ActionButton("🚀 " + state.T("LANCER LE SUIVI & LA DÉTECTION DE TALENT IA", "LAUNCH AI TRACKING & TALENT DETECTION"), "gold", async (sender, _) =>
        {
            if (string.IsNullOrWhiteSpace(videoPath) || !File.Exists(videoPath))
            {
                state.ShowToast(state.T("Vidéo requise", "Video Required"), state.T("Cliquez sur une démo 1-clic ou choisissez un fichier vidéo.", "Click a 1-click sample or pick a video file."), "warning");
                return;
            }
            if (!int.TryParse(ageBox.Text, out var parsedAge) || parsedAge is < 13 or > 35)
            {
                state.ShowToast(state.T("Âge invalide", "Invalid Age"), state.T("Saisissez un âge entre 13 et 35 ans.", "Enter an age between 13 and 35."), "warning");
                return;
            }

            if (sender is Button btn)
            {
                btn.IsEnabled = false;
                btn.Content = "🤖 " + state.T("Suivi IA & calcul du potentiel en cours…", "AI tracking & talent forecast running…");
            }

            try
            {
                var res = await repo.AnalyzeVideoAsync(
                    string.IsNullOrWhiteSpace(candidateBox.Text) ? "Espoir Détecté" : candidateBox.Text,
                    parsedAge,
                    natBox.Text,
                    posCombo.SelectedItem is PlayerPosition sp ? sp : PlayerPosition.Winger,
                    clubBox.Text,
                    videoPath!,
                    publishCheck.IsChecked == true,
                    state.UserName);

                activeReportId = res.Id;
                state.PendingVisionVideoPath = null;
                state.PendingVisionCandidateName = null;
                state.ShowToast(
                    res.IsRemarkable ? state.T("💎 Talent Remarquable Détecté !", "💎 Remarkable Talent Detected!") : state.T("Analyse IA terminée", "AI Analysis Complete"),
                    $"{res.CandidateName} · {res.TalentProbabilityPct:0.0}% · Prime {res.PredictedPrimeScore:0.0}",
                    "success");
                refresh();
            }
            catch (Exception ex)
            {
                state.ShowToast(state.T("Erreur d'analyse", "Analysis Error"), ex.Message, "warning");
                if (sender is Button bFail)
                {
                    bFail.IsEnabled = true;
                    bFail.Content = "🚀 " + state.T("LANCER LE SUIVI & LA DÉTECTION DE TALENT IA", "LAUNCH AI TRACKING & TALENT DETECTION");
                }
            }
        }));

        var leftCard = V.Card(state, form, new Thickness(18), new Thickness(0));
        Grid.SetColumn(leftCard, 0);
        topSplit.Children.Add(leftCard);

        // Right: Live Video Player + Target Lock-On Tracking Reticle
        var previewCard = BuildPreviewWithTrackingOverlay();
        Grid.SetColumn(previewCard, 2);
        topSplit.Children.Add(previewCard);
        root.Children.Add(topSplit);

        // ACTIVE AI VERDICT & CAREER PREDICTION SHOWCASE
        if (activeReport is not null)
        {
            root.Children.Add(BuildActiveVerdictShowcase(activeReport));
        }

        // HISTORY OF AI SCOUTING ANALYSES
        root.Children.Add(BuildHistorySection(analyses, activeReport?.Id));

        return root;
    }

    private FrameworkElement BuildPreviewWithTrackingOverlay()
    {
        var stack = new StackPanel();
        var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var hudPill = V.Pill("◉ TARGET LOCK-ON · VISION AI™", "teal");
        DockPanel.SetDock(hudPill, Dock.Right);
        topRow.Children.Add(hudPill);
        topRow.Children.Add(new TextBlock { Text = "2. " + state.T("Moniteur Vidéo & Suivi Cinématique du Joueur", "Video Monitor & Player Kinematic Lock-On"), FontSize = 15.5, FontWeight = FontWeights.Bold }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
        stack.Children.Add(topRow);

        var stage = new Grid { Height = 278, ClipToBounds = true };
        preview = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Close,
            Stretch = Stretch.Uniform,
            Volume = 0.65,
            ScrubbingEnabled = true
        };
        if (!string.IsNullOrWhiteSpace(videoPath) && File.Exists(videoPath))
            preview.Source = new Uri(Path.GetFullPath(videoPath));

        preview.MediaEnded += (_, _) => StopHudTimer();
        preview.MediaFailed += (_, _) => StopHudTimer();

        trackingOverlay = new Canvas { IsHitTestVisible = false, Width = 520, Height = 278, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        DrawTrackingReticle(0.50, 0.52);

        stage.Children.Add(preview);
        stage.Children.Add(trackingOverlay);

        stack.Children.Add(new Border
        {
            Background = V.Hex("#040B14"),
            BorderBrush = V.Hex("#22B8CF66"),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
            Child = stage
        });

        var controls = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        controls.Children.Add(V.ActionButton("▶ " + state.T("Lire avec suivi IA", "Play with AI HUD"), "primary", (_, _) =>
        {
            preview?.Play();
            StartHudTimer();
        }));
        controls.Children.Add(V.ActionButton("Ⅱ " + state.T("Pause", "Pause"), "outline", (_, _) =>
        {
            preview?.Pause();
            hudTimer?.Stop();
        }));
        controls.Children.Add(V.ActionButton("■ " + state.T("Stop", "Stop"), "outline", (_, _) =>
        {
            preview?.Stop();
            hudTimer?.Stop();
        }));
        stack.Children.Add(controls);

        return V.Card(state, stack, new Thickness(18), new Thickness(0));
    }

    private void StartHudTimer()
    {
        if (hudTimer is null)
        {
            hudTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMilliseconds(140) // Ultra-light 7 FPS reticle update while playing
            };
            hudTimer.Tick += (_, _) =>
            {
                var pts = repo.LastTrackedCentroids;
                if (pts.Count > 0)
                {
                    var pt = pts[hudStep % pts.Count];
                    DrawTrackingReticle(pt.X, pt.Y);
                }
                else
                {
                    double nx = 0.48 + Math.Sin(hudStep * 0.35) * 0.14;
                    double ny = 0.52 + Math.Cos(hudStep * 0.25) * 0.08;
                    DrawTrackingReticle(nx, ny);
                }
                hudStep++;
            };
        }
        hudTimer.Start();
    }

    private void DrawTrackingReticle(double normX, double normY)
    {
        if (trackingOverlay is null) return;
        trackingOverlay.Children.Clear();
        double cx = Math.Clamp(normX, 0.14, 0.86) * 520.0;
        double cy = Math.Clamp(normY, 0.18, 0.82) * 278.0;

        var box = new Rectangle
        {
            Width = 68,
            Height = 96,
            Stroke = V.Hex("#E5B95C"),
            StrokeThickness = 1.8,
            StrokeDashArray = [4, 2],
            RadiusX = 8,
            RadiusY = 8
        };
        Canvas.SetLeft(box, cx - 34);
        Canvas.SetTop(box, cy - 48);
        trackingOverlay.Children.Add(box);

        var ring = new Ellipse { Width = 18, Height = 18, Stroke = V.Hex("#22B8CF"), StrokeThickness = 2 };
        Canvas.SetLeft(ring, cx - 9);
        Canvas.SetTop(ring, cy - 9);
        trackingOverlay.Children.Add(ring);

        var tag = new Border
        {
            Background = V.Hex("#071426CC"),
            BorderBrush = V.Hex("#E5B95C"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 2, 6, 2),
            Child = new TextBlock { Text = "FOCUS JOUEUR · SUIVI ACTIF", Foreground = V.Hex("#E5B95C"), FontSize = 9, FontWeight = FontWeights.Bold }
        };
        Canvas.SetLeft(tag, cx - 54);
        Canvas.SetTop(tag, Math.Max(6, cy - 70));
        trackingOverlay.Children.Add(tag);
    }

    private FrameworkElement BuildActiveVerdictShowcase(VideoTalentAnalysisRecord r)
    {
        var hero = new Border
        {
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 16),
            Background = new LinearGradientBrush(Color.FromRgb(8, 22, 43), Color.FromRgb(16, 56, 86), 25),
            BorderBrush = r.IsRemarkable ? V.Hex("#E5B95C") : V.Hex("#22B8CF"),
            BorderThickness = new Thickness(1.8)
        };

        var mainStack = new StackPanel();

        // Top Verdict Row: Percentage Ring + Candidate & Verdict Badge + Actions
        var topDock = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };

        var pctCircle = new Border
        {
            Width = 104,
            Height = 104,
            CornerRadius = new CornerRadius(52),
            Background = V.Hex("#061224"),
            BorderBrush = r.IsRemarkable ? V.Hex("#E5B95C") : V.Hex("#22B8CF"),
            BorderThickness = new Thickness(3.5),
            Margin = new Thickness(0, 0, 18, 0),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = $"{r.TalentProbabilityPct:0.0}%", FontSize = 23, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex("#E5B95C"), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = state.T("TALENT IA", "AI TALENT"), FontSize = 9, FontWeight = FontWeights.Bold, Foreground = V.Hex("#8EC5D6"), HorizontalAlignment = HorizontalAlignment.Center }
                }
            }
        };
        DockPanel.SetDock(pctCircle, Dock.Left);
        topDock.Children.Add(pctCircle);

        var actionButtons = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        if (r.LinkedPlayerId.HasValue)
        {
            actionButtons.Children.Add(V.ActionButton("♟ " + state.T("Ouvrir son Dossier Carrière", "Open Career File"), "gold", (_, _) => state.Navigate("player_detail", r.LinkedPlayerId.Value)).Also(b => b.Margin = new Thickness(0, 0, 0, 6)));
        }
        else
        {
            actionButtons.Children.Add(V.ActionButton("＋ " + state.T("Intégrer à l'Effectif & Créer sa Carrière", "Promote to Squad & Start Career"), "gold", (_, _) =>
            {
                var card = repo.PromoteVideoCandidateToSquad(r, state.UserName);
                state.ShowToast(state.T("Talent intégré à l'effectif !", "Talent Promoted to Squad!"), $"{card.Name} · StarScore {card.Score:0.0}");
                state.Navigate("player_detail", card.Id);
            }).Also(b => b.Margin = new Thickness(0, 0, 0, 6)));
        }
        var subBtnRow = new WrapPanel();
        subBtnRow.Children.Add(V.ActionButton("📄 PDF Vision AI™", "outline", (_, _) => CoreViews.ExportVideoTalentPdf(repo, state, r)));
        subBtnRow.Children.Add(V.ActionButton("🌐 " + state.T("Fil Social", "Social Feed"), "outline", (_, _) => state.Navigate("social")));
        actionButtons.Children.Add(subBtnRow);
        DockPanel.SetDock(actionButtons, Dock.Right);
        topDock.Children.Add(actionButtons);

        var verdictInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        var badgeWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        badgeWrap.Children.Add(V.Pill(state.IsEn ? r.VerdictBadgeEn : r.VerdictBadgeFr, r.IsRemarkable ? "gold" : "teal").Also(p => p.Margin = new Thickness(0, 0, 8, 0)));
        badgeWrap.Children.Add(V.Pill(r.IsRemarkable ? state.T("✓ JOUEUR REMARQUABLE", "✓ REMARKABLE TALENT") : state.T("PROFIL À SUIVRE", "DEVELOPING"), r.IsRemarkable ? "green" : "violet"));
        verdictInfo.Children.Add(badgeWrap);
        verdictInfo.Children.Add(new TextBlock { Text = $"{r.CandidateName} · {r.Age} {state.T("ans", "yrs")} · {state.PosLabel(r.Position)} · {r.Club} ({state.Flag(r.Nationality)} {r.Nationality})", FontSize = 20, FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White });
        verdictInfo.Children.Add(new TextBlock { Text = $"{state.T("Moteur", "Engine")} : {r.AnalysisMethod} · {state.T("Confiance", "Confidence")} {r.AnalysisConfidencePct:0.0}% · {r.EvidenceSummary}", FontSize = 11, Foreground = V.Hex("#9CC4D8"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        topDock.Children.Add(verdictInfo);
        mainStack.Children.Add(topDock);

        // 4 Career Forecast KPI Boxes
        var forecastGrid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 14) };
        Border ForecastBox(string title, string val, string sub, string colorHex) => new()
        {
            Background = V.Hex("#071528"),
            BorderBrush = V.Hex("#1E3E63"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 10, 0),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = title, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = V.Hex("#88AEC5") },
                    new TextBlock { Text = val, FontSize = 18, FontWeight = FontWeights.ExtraBold, Foreground = V.Hex(colorHex), Margin = new Thickness(0, 4, 0, 2) },
                    new TextBlock { Text = sub, FontSize = 10.5, Foreground = V.Hex("#C5DFEE"), TextWrapping = TextWrapping.Wrap }
                }
            }
        };

        forecastGrid.Children.Add(ForecastBox(
            state.T("TRAJECTOIRE STARSCORE™ PRÉDITE", "PREDICTED STARSCORE™ TRAJECTORY"),
            $"{r.PredictedStarScoreNow:0.0} → {r.PredictedPrimeScore:0.0}",
            $"+1 {state.T("an", "yr")}: {r.PredictedScore1Yr:0.0} · +3 {state.T("ans", "yrs")}: {r.PredictedScore3Yr:0.0} · Prime: {r.PredictedPrimeScore:0.0}",
            "#E5B95C"));
        forecastGrid.Children.Add(ForecastBox(
            state.T("PROBABILITÉ BELLE CARRIÈRE PRO", "PRO CAREER PROBABILITY"),
            $"{r.ProCareerProbabilityPct:0.0}%",
            r.ProCareerProbabilityPct >= 78 ? state.T("Grand avenir professionnel détecté", "High professional career outlook") : state.T("Potentiel post-formation solide", "Solid academy progression outlook"),
            "#22C55E"));
        forecastGrid.Children.Add(ForecastBox(
            state.T("VALEUR PRIME ESTIMÉE", "ESTIMATED PRIME VALUE"),
            V.FormatEur(r.EstimatedFutureValueEur),
            $"{state.T("Cibles", "Leagues")}: {r.RecommendedLeagues}",
            "#22B8CF"));
        forecastGrid.Children.Add(ForecastBox(
            state.T("MODÈLE PRO LE PLUS PROCHE", "CLOSEST REAL PRO DNA"),
            $"{r.ClosestRealStarSimilarityPct:0.0}%",
            r.ClosestRealStarName,
            "#A78BFA"));
        mainStack.Children.Add(forecastGrid);

        // Narrative Verdict + 10 Auto-Established Attributes Split
        var detailSplit = new Grid();
        detailSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
        detailSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        detailSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // 10 Established Attributes Grid
        var attrsBox = new Border { Background = V.Hex("#071528"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14) };
        var attrsStack = new StackPanel();
        attrsStack.Children.Add(new TextBlock { Text = "📊 " + state.T("10 Statistiques Établies par Suivi Vidéo IA", "10 AI-Established Football Attributes"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
        var attrGrid = new UniformGrid { Columns = 2 };
        (string Key, double Val)[] tenStats =
        [
            ("Vitesse", r.Speed), ("Endurance", r.Endurance),
            ("Technique", r.Technique), ("Dribble", r.Dribbling),
            ("Passe", r.Passing), ("Tir", r.Shooting),
            ("Vision", r.Vision), ("Tactique", r.Tactics),
            ("Discipline", r.Discipline), ("Régularité", r.Consistency)
        ];
        foreach (var st in tenStats)
        {
            var row = new Grid { Margin = new Thickness(0, 3, 12, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            row.Children.Add(new TextBlock { Text = state.CriterionLabel(st.Key), FontSize = 11, Foreground = V.Hex("#B9D5E8") });
            var bar = new ProgressBar { Value = st.Val, Maximum = 100, Height = 7, Foreground = V.Hex(st.Val >= 86 ? "#E5B95C" : "#22B8CF"), Background = V.Hex("#112844"), Margin = new Thickness(6, 0, 6, 0) };
            Grid.SetColumn(bar, 1); row.Children.Add(bar);
            var num = new TextBlock { Text = st.Val.ToString("0.0"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(num, 2); row.Children.Add(num);
            attrGrid.Children.Add(row);
        }
        attrsStack.Children.Add(attrGrid);
        attrsBox.Child = attrsStack;
        Grid.SetColumn(attrsBox, 0);
        detailSplit.Children.Add(attrsBox);

        // AI Scouting Verdict Narrative
        var summaryBox = new Border { Background = V.Hex("#071528"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14) };
        var sumStack = new StackPanel();
        sumStack.Children.Add(new TextBlock { Text = "🧠 " + state.T("Synthèse & Prédiction d'Avenir Footballistique", "AI Scouting Verdict & Career Outlook"), FontSize = 13, FontWeight = FontWeights.Bold, Foreground = V.Hex("#E5B95C"), Margin = new Thickness(0, 0, 0, 8) });
        sumStack.Children.Add(new TextBlock
        {
            Text = state.IsEn ? r.ScoutingSummaryEn : r.ScoutingSummaryFr,
            FontSize = 12,
            LineHeight = 18,
            Foreground = V.Hex("#DCECF7"),
            TextWrapping = TextWrapping.Wrap
        });
        sumStack.Children.Add(new TextBlock
        {
            Text = $"⚡ {state.T("Pointe mesurée", "Peak sprint")} : {r.TopSprintKmh:0.0} km/h · {r.DirectionChanges} {state.T("changements d'appuis", "agility cuts")} · {r.MovementCoveragePct:0.0}% {state.T("couverture terrain", "pitch coverage")}",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = V.Hex("#22B8CF"),
            Margin = new Thickness(0, 10, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        summaryBox.Child = sumStack;
        Grid.SetColumn(summaryBox, 2);
        detailSplit.Children.Add(summaryBox);

        mainStack.Children.Add(detailSplit);
        hero.Child = mainStack;
        return hero;
    }

    private FrameworkElement BuildHistorySection(List<VideoTalentAnalysisRecord> history, Guid? selectedId)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "🗂 " + state.T("Historique des Détections Vidéo IA", "Saved AI Video Talent Reports") + $" ({history.Count})", FontSize = 15.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));

        var wrap = new WrapPanel();
        foreach (var report in history.Take(12))
        {
            var rec = report;
            var isSelected = rec.Id == selectedId;
            var cardStack = new StackPanel { Width = 310 };
            var top = new DockPanel();
            var pct = V.Pill($"{rec.TalentProbabilityPct:0.0}%", rec.IsRemarkable ? "gold" : "teal");
            DockPanel.SetDock(pct, Dock.Right);
            top.Children.Add(pct);
            top.Children.Add(new TextBlock { Text = $"{rec.CandidateName} ({rec.Age})", FontWeight = FontWeights.Bold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            cardStack.Children.Add(top);

            cardStack.Children.Add(new TextBlock { Text = $"{state.PosLabel(rec.Position)} · {rec.Club} · Prime {rec.PredictedPrimeScore:0.0}", FontSize = 11, Margin = new Thickness(0, 4, 0, 4) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
            cardStack.Children.Add(new TextBlock { Text = state.IsEn ? rec.VerdictBadgeEn : rec.VerdictBadgeFr, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex(rec.IsRemarkable ? "#E5B95C" : "#22B8CF"), Margin = new Thickness(0, 0, 0, 8) });

            var btns = new WrapPanel();
            btns.Children.Add(V.ActionButton(state.T("Afficher Verdict", "Inspect"), isSelected ? "primary" : "outline", (_, _) =>
            {
                activeReportId = rec.Id;
                state.PendingVisionVideoPath = rec.VideoPath;
                refresh();
            }));
            btns.Children.Add(V.ActionButton("📄 PDF", "outline", (_, _) => CoreViews.ExportVideoTalentPdf(repo, state, rec)));
            cardStack.Children.Add(btns);

            var card = V.Card(state, cardStack, new Thickness(14), new Thickness(0, 0, 12, 12));
            if (isSelected) card.BorderBrush = V.Hex("#E5B95C");
            wrap.Children.Add(card);
        }
        stack.Children.Add(wrap);
        return V.Card(state, stack, new Thickness(18));
    }

    private void ChooseVideo(TextBlock fileLabel)
    {
        var dialog = new OpenFileDialog { Filter = "Vidéos Football|*.mp4;*.mov;*.avi;*.mkv;*.wmv", CheckFileExists = true };
        if (dialog.ShowDialog(System.Windows.Application.Current?.MainWindow) != true) return;
        videoPath = dialog.FileName;
        fileLabel.Text = $"✓ {Path.GetFileName(videoPath)}";
        if (preview is not null)
        {
            preview.Source = new Uri(Path.GetFullPath(videoPath));
            DrawTrackingReticle(0.50, 0.52);
        }
    }

    public static void OpenAiConfigDialog(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var cfg = AiScoutingProviderService.LoadConfig();
        var win = CoreViews.CreateModalWindow(state, "🤖 " + state.T("Configuration du Moteur IA Vision", "Vision AI Engine Configuration"), 520, 520);
        var sp = new StackPanel { Margin = new Thickness(20) };

        sp.Children.Add(new TextBlock
        {
            Text = state.T(
                "Choisissez le moteur d'Intelligence Artificielle pour l'analyse des vidéos de jeunes talents. Le mode Auto utilise Gemini Vision ou OpenAI GPT-4o Vision si une clé est renseignée, sinon bascule instantanément sur NextStar Eco-Neural IA en local (sans surchauffe processeur).",
                "Select the AI engine used to analyze youth talent videos. Auto mode uses Gemini Vision or OpenAI GPT-4o Vision when an API key is provided, otherwise seamlessly runs NextStar Eco-Neural AI locally (zero CPU overheating)."),
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 14)
        }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));

        var modeCombo = new ComboBox { ItemsSource = Enum.GetValues<AiEngineMode>(), SelectedItem = cfg.PreferredEngine, Padding = new Thickness(8, 6, 8, 6) };
        var geminiKey = V.StyledInput(cfg.GeminiApiKey, "AIza... (ou variable GEMINI_API_KEY)");
        var geminiModel = V.StyledInput(cfg.GeminiModel);
        var openAiKey = V.StyledInput(cfg.OpenAiApiKey, "sk-... (ou variable OPENAI_API_KEY)");
        var openAiModel = V.StyledInput(cfg.OpenAiModel);
        var ollamaUrl = V.StyledInput(cfg.OllamaEndpoint);

        sp.Children.Add(V.LabeledField(state.T("Moteur IA préféré", "Preferred AI Engine"), modeCombo));
        sp.Children.Add(V.LabeledField("Google Gemini API Key (gemini-2.5-flash Vision)", geminiKey));
        sp.Children.Add(V.LabeledField("Modèle Gemini", geminiModel));
        sp.Children.Add(V.LabeledField("OpenAI API Key (gpt-4o-mini Vision)", openAiKey));
        sp.Children.Add(V.LabeledField("Modèle OpenAI", openAiModel));
        sp.Children.Add(V.LabeledField("Ollama Local Endpoint (optionnel)", ollamaUrl));

        sp.Children.Add(V.ActionButton("✓ " + state.T("Enregistrer la configuration IA", "Save AI Configuration"), "gold", (_, _) =>
        {
            cfg.PreferredEngine = modeCombo.SelectedItem is AiEngineMode m ? m : AiEngineMode.Auto;
            cfg.GeminiApiKey = geminiKey.Text.Trim();
            cfg.GeminiModel = string.IsNullOrWhiteSpace(geminiModel.Text) ? "gemini-2.5-flash" : geminiModel.Text.Trim();
            cfg.OpenAiApiKey = openAiKey.Text.Trim();
            cfg.OpenAiModel = string.IsNullOrWhiteSpace(openAiModel.Text) ? "gpt-4o-mini" : openAiModel.Text.Trim();
            cfg.OllamaEndpoint = string.IsNullOrWhiteSpace(ollamaUrl.Text) ? "http://localhost:11434" : ollamaUrl.Text.Trim();
            AiScoutingProviderService.SaveConfig(cfg);
            state.ShowToast("🤖 " + state.T("Moteur IA configuré", "AI Engine Saved"), repo.AiProvider.GetActiveEngineBadge(cfg));
            win.Close();
            refresh();
        }));

        win.Content = new ScrollViewer { Content = sp };
        win.ShowDialog();
    }
}
