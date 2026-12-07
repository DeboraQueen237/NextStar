using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using NextStar.Desktop.Services;
using NextStar.Shared;

namespace NextStar.Desktop.Controls;

public static class VisualControlsFactory
{
    public static SolidColorBrush Hex(string hex)
    {
        try
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            b.Freeze();
            return b;
        }
        catch { return Brushes.SteelBlue; }
    }

    public static BitmapImage? LoadBitmapSafe(string? path, int decodeWidth = 320)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(System.IO.Path.GetFullPath(path), UriKind.Absolute);
            bmp.DecodePixelWidth = decodeWidth;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    public static FrameworkElement CreatePlayerPortrait(string? photoPath, AvatarDto avatar, double size = 56)
    {
        var bmp = LoadBitmapSafe(photoPath, (int)(size * 2.2));
        if (bmp is not null)
        {
            var border = new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size / 2),
                BorderBrush = Hex("#E5B95C"),
                BorderThickness = new Thickness(size >= 90 ? 2.5 : 1.5),
                Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }
            };
            return border;
        }

        // Vector FIFA-style athlete portrait when no photo file is set
        return CreateVectorFifaPortrait(avatar, size);
    }

    public static Canvas CreateVectorFifaPortrait(AvatarDto a, double size = 96)
    {
        var scale = size / 100.0;
        var canvas = new Canvas { Width = size, Height = size, ClipToBounds = true };

        var bg = new Ellipse { Width = size, Height = size, Fill = new RadialGradientBrush(Hex(a.JerseySecondary).Color, Hex("#09192F").Color) };
        canvas.Children.Add(bg);

        // Shoulders / Jersey
        var jersey = new Polygon
        {
            Points = [new Point(14 * scale, 100 * scale), new Point(23 * scale, 67 * scale), new Point(77 * scale, 67 * scale), new Point(86 * scale, 100 * scale)],
            Fill = Hex(a.JerseyPrimary),
            Stroke = Hex(a.JerseySecondary),
            StrokeThickness = 2.2 * scale
        };
        canvas.Children.Add(jersey);

        if (a.JerseyPattern.Equals("stripes", StringComparison.OrdinalIgnoreCase))
        {
            for (int sx = 34; sx <= 62; sx += 14)
            {
                var stripe = new Rectangle { Width = 5 * scale, Height = 32 * scale, Fill = Hex(a.JerseySecondary), Opacity = 0.7 };
                Canvas.SetLeft(stripe, sx * scale); Canvas.SetTop(stripe, 68 * scale);
                canvas.Children.Add(stripe);
            }
        }
        else if (a.JerseyPattern.Equals("hoop", StringComparison.OrdinalIgnoreCase))
        {
            var hoop = new Rectangle { Width = 52 * scale, Height = 8 * scale, Fill = Hex(a.JerseySecondary), Opacity = 0.75 };
            Canvas.SetLeft(hoop, 24 * scale); Canvas.SetTop(hoop, 78 * scale);
            canvas.Children.Add(hoop);
        }

        // Neck & Head
        var neck = new Rectangle { Width = 14 * scale, Height = 12 * scale, Fill = Hex(a.SkinTone) };
        Canvas.SetLeft(neck, 43 * scale); Canvas.SetTop(neck, 60 * scale);
        canvas.Children.Add(neck);

        var head = new Ellipse { Width = 36 * scale, Height = 43 * scale, Fill = Hex(a.SkinTone) };
        Canvas.SetLeft(head, 32 * scale); Canvas.SetTop(head, 23 * scale);
        canvas.Children.Add(head);

        // Distinct FIFA Hairstyles (afro, curls, braids, fade, short)
        if (a.HairStyle.Equals("afro", StringComparison.OrdinalIgnoreCase) || a.HairStyle.Equals("curls", StringComparison.OrdinalIgnoreCase))
        {
            var afro = new Ellipse { Width = 44 * scale, Height = 26 * scale, Fill = Hex(a.HairColor) };
            Canvas.SetLeft(afro, 28 * scale); Canvas.SetTop(afro, 13 * scale);
            canvas.Children.Add(afro);
        }
        else if (a.HairStyle.Equals("braids", StringComparison.OrdinalIgnoreCase))
        {
            var cap = new Polygon
            {
                Points = [new Point(30 * scale, 38 * scale), new Point(34 * scale, 18 * scale), new Point(50 * scale, 15 * scale), new Point(66 * scale, 18 * scale), new Point(70 * scale, 38 * scale), new Point(50 * scale, 30 * scale)],
                Fill = Hex(a.HairColor)
            };
            canvas.Children.Add(cap);
        }
        else
        {
            var hair = new Polygon
            {
                Points = [new Point(32 * scale, 38 * scale), new Point(36 * scale, 20 * scale), new Point(50 * scale, 17 * scale), new Point(64 * scale, 20 * scale), new Point(68 * scale, 38 * scale), new Point(50 * scale, 31 * scale)],
                Fill = Hex(a.HairColor)
            };
            canvas.Children.Add(hair);
        }

        if (a.Accessory.Equals("headband", StringComparison.OrdinalIgnoreCase))
        {
            var band = new Rectangle { Width = 36 * scale, Height = 4.5 * scale, Fill = Hex("#E5B95C"), RadiusX = 2, RadiusY = 2 };
            Canvas.SetLeft(band, 32 * scale); Canvas.SetTop(band, 32 * scale);
            canvas.Children.Add(band);
        }

        // Eyes & Eyebrows
        var eyeL = new Ellipse { Width = 4 * scale, Height = 4 * scale, Fill = Hex("#0F172A") };
        Canvas.SetLeft(eyeL, 41 * scale); Canvas.SetTop(eyeL, 41 * scale);
        var eyeR = new Ellipse { Width = 4 * scale, Height = 4 * scale, Fill = Hex("#0F172A") };
        Canvas.SetLeft(eyeR, 55 * scale); Canvas.SetTop(eyeR, 41 * scale);
        canvas.Children.Add(eyeL); canvas.Children.Add(eyeR);

        // Facial hair / Mouth
        if (a.FacialHair.Equals("beard", StringComparison.OrdinalIgnoreCase) || a.FacialHair.Equals("goatee", StringComparison.OrdinalIgnoreCase))
        {
            var beard = new Ellipse { Width = 24 * scale, Height = 12 * scale, Fill = Hex(a.HairColor), Opacity = 0.72 };
            Canvas.SetLeft(beard, 38 * scale); Canvas.SetTop(beard, 53 * scale);
            canvas.Children.Add(beard);
        }

        var smile = new Rectangle { Width = 8 * scale, Height = 2 * scale, Fill = Brushes.White, RadiusX = 1, RadiusY = 1 };
        Canvas.SetLeft(smile, 46 * scale); Canvas.SetTop(smile, 55 * scale);
        canvas.Children.Add(smile);

        // Shirt number
        var num = new TextBlock
        {
            Text = a.ShirtNumber.ToString(),
            Foreground = Brushes.White,
            FontWeight = FontWeights.ExtraBold,
            FontSize = Math.Max(9, 14 * scale)
        };
        Canvas.SetLeft(num, (a.ShirtNumber >= 10 ? 41 : 45) * scale); Canvas.SetTop(num, 74 * scale);
        canvas.Children.Add(num);

        return canvas;
    }

    // =========================================================================
    // SIGNATURE FIFA ULTIMATE TEAM + REAL PHOTO HOLOGRAPHIC STARCARD™
    // =========================================================================
    public static Border CreateFifaStarCard(PlayerCardDto p, DesktopAppState state, Action<Guid>? onClick = null, double width = 232)
    {
        var hasEvaluation = p.Evaluations > 0;
        var isSupernova = hasEvaluation && p.Score >= 90;
        var isRising = hasEvaluation && p.Score >= 82 && p.Score < 90;

        var grad = isSupernova
            ? new LinearGradientBrush(Color.FromRgb(10, 25, 48), Color.FromRgb(26, 62, 102), 45)
            : isRising
                ? new LinearGradientBrush(Color.FromRgb(8, 28, 48), Color.FromRgb(17, 79, 104), 45)
                : new LinearGradientBrush(Color.FromRgb(18, 25, 50), Color.FromRgb(42, 54, 98), 45);

        var borderColor = isSupernova ? Hex("#E5B95C") : isRising ? Hex("#38BDF8") : Hex("#A78BFA");

        var card = new Border
        {
            Width = width,
            CornerRadius = new CornerRadius(18, 18, 28, 28),
            Background = grad,
            BorderBrush = borderColor,
            BorderThickness = new Thickness(1.8),
            Padding = new Thickness(14, 12, 14, 12),
            Margin = new Thickness(0, 0, 14, 14),
            Cursor = onClick is not null ? Cursors.Hand : Cursors.Arrow,
            ToolTip = string.IsNullOrWhiteSpace(p.RealHeadlineFr) ? p.Name : (state.IsEn ? p.RealHeadlineEn : p.RealHeadlineFr),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Opacity = 0.38, Color = Colors.Black }
        };

        var root = new StackPanel();

        // Top section: OVR + Pos + Flag + Real Portrait Photo
        var topGrid = new Grid { Height = 128 };
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
        topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var ovrStack = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        ovrStack.Children.Add(new TextBlock
        {
            Text = hasEvaluation ? ((int)Math.Round(p.Score)).ToString() : "—",
            FontSize = hasEvaluation ? 34 : 28,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Hex("#E5B95C"),
            LineHeight = 34
        });
        ovrStack.Children.Add(new TextBlock
        {
            Text = state.PosShort(p.PositionEnum),
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = Hex("#E2F3FA"),
            Margin = new Thickness(2, 0, 0, 2)
        });
        ovrStack.Children.Add(new TextBlock
        {
            Text = $"{state.Flag(p.Nationality)} #{p.Avatar.ShirtNumber}",
            FontSize = 12.5,
            Foreground = Brushes.White,
            Margin = new Thickness(0, 2, 0, 4)
        });
        var pulseBadge = new Border
        {
            Background = !hasEvaluation ? Hex("#FFFFFF18") : p.Trend >= 0 ? Hex("#22C55E33") : Hex("#F8717133"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(5, 2, 5, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock
            {
                Text = hasEvaluation ? $"{(p.Trend >= 0 ? "↗" : "↘")}{Math.Abs(p.Trend):0.0}" : state.T("À coter", "Unrated"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = !hasEvaluation ? Hex("#D5E3EE") : p.Trend >= 0 ? Hex("#4ADE80") : Hex("#FCA5A5")
            }
        };
        ovrStack.Children.Add(pulseBadge);
        Grid.SetColumn(ovrStack, 0);
        topGrid.Children.Add(ovrStack);

        // Real Photo Portrait Frame (with FIFA golden ring)
        var photoHost = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var bmp = LoadBitmapSafe(p.PhotoPath, 260);
        if (bmp is not null)
        {
            var photoFrame = new Border
            {
                Width = 114,
                Height = 118,
                CornerRadius = new CornerRadius(16),
                BorderBrush = borderColor,
                BorderThickness = new Thickness(2),
                Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top }
            };
            photoHost.Children.Add(photoFrame);
        }
        else
        {
            photoHost.Children.Add(CreateVectorFifaPortrait(p.Avatar, 112));
        }

        // Mini club color crest badge at bottom-right of portrait
        var kitCrest = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(13),
            Background = Hex(p.Avatar.JerseyPrimary),
            BorderBrush = Hex("#E5B95C"),
            BorderThickness = new Thickness(1.5),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -4, -2),
            Child = new TextBlock
            {
                Text = p.Avatar.ShirtNumber.ToString(),
                Foreground = Brushes.White,
                FontSize = 10,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        photoHost.Children.Add(kitCrest);

        Grid.SetColumn(photoHost, 1);
        topGrid.Children.Add(photoHost);
        root.Children.Add(topGrid);

        // Nameplate
        var namePlate = new Border
        {
            Background = Hex("#050F1E99"),
            BorderBrush = Hex("#E5B95C55"),
            BorderThickness = new Thickness(0, 1, 0, 1),
            Padding = new Thickness(6, 6, 6, 6),
            Margin = new Thickness(-14, 6, -14, 8)
        };
        var npStack = new StackPanel();
        npStack.Children.Add(new TextBlock
        {
            Text = p.Name.ToUpperInvariant(),
            FontSize = 13.5,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        npStack.Children.Add(new TextBlock
        {
            Text = $"{p.Club} · {(p.BirthDateApproximate ? "≈" : "")}{p.Age} {state.T("ans", "yrs")}",
            FontSize = 10.5,
            Foreground = Hex("#A5C9DB"),
            TextAlignment = TextAlignment.Center
        });
        npStack.Children.Add(new TextBlock
        {
            Text = hasEvaluation ? $"✦ {state.ArchetypeLabel(p.Archetype)} · {p.DnaCode}" : state.T("Évaluation à réaliser", "Evaluation needed"),
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Hex("#F5D27A"),
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        });
        namePlate.Child = npStack;
        root.Children.Add(namePlate);

        // 6 FIFA Stats Grid
        var isGk = p.FifaStats.IsGoalkeeper;
        var statsGrid = new UniformGridShort(3, 2);
        (int Val, string Lbl)[] statPairs =
        [
            (p.FifaStats.Pace, isGk ? "REF" : state.T("VIT", "PAC")),
            (p.FifaStats.Dribbling, isGk ? state.T("SOR", "SWP") : "DRI"),
            (p.FifaStats.Shooting, isGk ? state.T("ARR", "SAV") : state.T("TIR", "SHO")),
            (p.FifaStats.Defending, isGk ? state.T("PLA", "POS") : "DEF"),
            (p.FifaStats.Passing, isGk ? state.T("JAP", "KCK") : "PAS"),
            (p.FifaStats.Physical, isGk ? "DIS" : "PHY")
        ];
        var uGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 3, Margin = new Thickness(6, 0, 6, 6) };
        foreach (var sp in statPairs)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 4, 2) };
            row.Children.Add(new TextBlock { Text = hasEvaluation ? sp.Val.ToString() : "—", FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White, Width = 24, FontSize = 12.5 });
            row.Children.Add(new TextBlock { Text = sp.Lbl, Foreground = Hex("#9AC0D4"), FontSize = 11, FontWeight = FontWeights.SemiBold });
            uGrid.Children.Add(row);
        }
        root.Children.Add(uGrid);

        // Footer tier + market value
        var footer = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var tierTxt = new TextBlock { Text = hasEvaluation ? state.CategoryLabel(p.Category) : state.T("Non évalué", "Not rated"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Hex("#E5B95C") };
        var valTxt = new TextBlock { Text = FormatEur(p.MarketValueEur), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Hex("#7CE8F8"), HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(valTxt, Dock.Right);
        footer.Children.Add(valTxt);
        footer.Children.Add(tierTxt);
        root.Children.Add(footer);

        card.Child = root;

        if (onClick is not null)
        {
            card.MouseEnter += (_, _) => card.RenderTransform = new TranslateTransform(0, -4);
            card.MouseLeave += (_, _) => card.RenderTransform = Transform.Identity;
            card.MouseLeftButtonUp += (_, _) => onClick(p.Id);
        }

        return card;
    }

    public static string FormatEur(decimal eur) =>
        eur <= 0 ? "—" : eur >= 1_000_000m ? $"{eur / 1_000_000m:0.#} M€" : $"{eur / 1_000m:0} K€";

    // =========================================================================
    // 5-PILLAR STARSCORE™ CONSTELLATION VECTOR CANVAS
    // =========================================================================
    public static Canvas CreateFivePillarStarCanvas(StarPillarsDto p, double score, DesktopAppState state, double size = 230)
    {
        var canvas = new Canvas { Width = size, Height = size };
        double cx = size / 2, cy = size / 2, outerR = size * 0.35, innerR = size * 0.14;

        double[] vals = [p.Technique, p.Physical, p.Mental, p.Tactical, p.Consistency];
        string[] labels = [state.T("Technique", "Technique"), state.T("Physique", "Physical"), "Mental", state.T("Tactique", "Tactical"), state.T("Régularité", "Consistency")];

        var ring = new Ellipse { Width = outerR * 2, Height = outerR * 2, Stroke = Hex("#3A6186"), StrokeThickness = 1, StrokeDashArray = [3, 3] };
        Canvas.SetLeft(ring, cx - outerR); Canvas.SetTop(ring, cy - outerR);
        canvas.Children.Add(ring);

        var maxPts = new PointCollection();
        var fillPts = new PointCollection();

        for (int i = 0; i < 5; i++)
        {
            double aOut = (-90 + i * 72) * Math.PI / 180.0;
            double aIn = (-90 + i * 72 + 36) * Math.PI / 180.0;
            maxPts.Add(new Point(cx + outerR * Math.Cos(aOut), cy + outerR * Math.Sin(aOut)));
            maxPts.Add(new Point(cx + innerR * Math.Cos(aIn), cy + innerR * Math.Sin(aIn)));

            double ratio = Math.Clamp(vals[i] / 100.0, 0.18, 1.0);
            double rOut = innerR * 0.6 + (outerR - innerR * 0.6) * ratio;
            double rIn = innerR * (0.55 + 0.45 * ratio);
            fillPts.Add(new Point(cx + rOut * Math.Cos(aOut), cy + rOut * Math.Sin(aOut)));
            fillPts.Add(new Point(cx + rIn * Math.Cos(aIn), cy + rIn * Math.Sin(aIn)));

            double lx = cx + (outerR + 24) * Math.Cos(aOut) - 32;
            double ly = cy + (outerR + 18) * Math.Sin(aOut) - 10;
            var lbl = new TextBlock
            {
                Text = $"{labels[i]}\n{(int)Math.Round(vals[i])}",
                Width = 64,
                TextAlignment = TextAlignment.Center,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = Hex("#E2F1FA")
            };
            Canvas.SetLeft(lbl, lx); Canvas.SetTop(lbl, ly);
            canvas.Children.Add(lbl);
        }

        canvas.Children.Add(new Polygon { Points = maxPts, Fill = Hex("#FFFFFF14"), Stroke = Hex("#5D8BB0"), StrokeThickness = 1 });
        canvas.Children.Add(new Polygon
        {
            Points = fillPts,
            Fill = new LinearGradientBrush(Color.FromArgb(225, 229, 185, 92), Color.FromArgb(225, 27, 127, 158), 45),
            Stroke = Hex("#E5B95C"),
            StrokeThickness = 2
        });

        var core = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22),
            Background = Hex("#0B1F3A"), BorderBrush = Hex("#E5B95C"), BorderThickness = new Thickness(2),
            Child = new TextBlock { Text = score.ToString("0.0"), Foreground = Hex("#E5B95C"), FontWeight = FontWeights.ExtraBold, FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        Canvas.SetLeft(core, cx - 22); Canvas.SetTop(core, cy - 22);
        canvas.Children.Add(core);

        return canvas;
    }

    // =========================================================================
    // OVERLAID RADAR COMPARISON VECTOR CANVAS
    // =========================================================================
    public static Canvas CreateRadarCanvas(IReadOnlyList<(string Label, double ValA, double ValB)> axes, bool dual, DesktopAppState state, double size = 250)
    {
        var canvas = new Canvas { Width = size, Height = size };
        int n = axes.Count;
        if (n < 3) return canvas;
        double cx = size / 2, cy = size / 2, maxR = size * 0.34;

        foreach (var pct in new[] { 0.33, 0.66, 1.0 })
        {
            var web = new PointCollection();
            for (int i = 0; i < n; i++)
            {
                double a = (-90 + i * 360.0 / n) * Math.PI / 180.0;
                web.Add(new Point(cx + maxR * pct * Math.Cos(a), cy + maxR * pct * Math.Sin(a)));
            }
            canvas.Children.Add(new Polygon { Points = web, Stroke = state.Brush("BorderSubtle"), StrokeThickness = 1 });
        }

        var ptsA = new PointCollection();
        var ptsB = new PointCollection();
        for (int i = 0; i < n; i++)
        {
            double a = (-90 + i * 360.0 / n) * Math.PI / 180.0;
            ptsA.Add(new Point(cx + maxR * (Math.Clamp(axes[i].ValA, 5, 100) / 100.0) * Math.Cos(a), cy + maxR * (Math.Clamp(axes[i].ValA, 5, 100) / 100.0) * Math.Sin(a)));
            ptsB.Add(new Point(cx + maxR * (Math.Clamp(axes[i].ValB, 5, 100) / 100.0) * Math.Cos(a), cy + maxR * (Math.Clamp(axes[i].ValB, 5, 100) / 100.0) * Math.Sin(a)));

            var lbl = new TextBlock
            {
                Text = axes[i].Label, Width = 72, TextAlignment = TextAlignment.Center,
                FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = state.Brush("FgMuted")
            };
            Canvas.SetLeft(lbl, cx + (maxR + 26) * Math.Cos(a) - 36);
            Canvas.SetTop(lbl, cy + (maxR + 18) * Math.Sin(a) - 8);
            canvas.Children.Add(lbl);
        }

        canvas.Children.Add(new Polygon { Points = ptsA, Fill = Hex("#22B8CF44"), Stroke = Hex("#22B8CF"), StrokeThickness = 2.2 });
        if (dual)
            canvas.Children.Add(new Polygon { Points = ptsB, Fill = Hex("#E5B95C44"), Stroke = Hex("#E5B95C"), StrokeThickness = 2.2, StrokeDashArray = [3, 2] });

        return canvas;
    }

    // =========================================================================
    // REUSABLE UI PRIMITIVES (Cards, Buttons, Pills, Inputs)
    // =========================================================================
    public static Border Card(DesktopAppState state, UIElement child, Thickness? padding = null, Thickness? margin = null)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = padding ?? new Thickness(18),
            Margin = margin ?? new Thickness(0, 0, 0, 16),
            BorderThickness = new Thickness(1),
            Child = child
        };
        b.SetResourceReference(Border.BackgroundProperty, "BgCard");
        b.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        return b;
    }

    public static Button ActionButton(string text, string style, RoutedEventHandler onClick)
    {
        var btn = new Button
        {
            Content = text,
            Padding = new Thickness(14, 8, 14, 8),
            Margin = new Thickness(0, 0, 8, 0),
            Cursor = Cursors.Hand,
            FontWeight = FontWeights.Bold,
            FontSize = 12.5,
            BorderThickness = new Thickness(style == "outline" ? 1 : 0)
        };

        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(Border));
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        tpl.VisualTree = bd;
        btn.Template = tpl;

        switch (style)
        {
            case "gold":
                btn.Background = Hex("#E5B95C");
                btn.Foreground = Hex("#0B1F3A");
                break;
            case "danger":
                btn.Background = Hex("#F8717128");
                btn.Foreground = Hex("#F87171");
                btn.BorderBrush = Hex("#F8717166");
                btn.BorderThickness = new Thickness(1);
                break;
            case "outline":
                btn.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
                btn.SetResourceReference(Control.ForegroundProperty, "FgHeading");
                btn.SetResourceReference(Control.BorderBrushProperty, "BorderSubtle");
                break;
            default: // primary
                btn.Background = new LinearGradientBrush(Color.FromRgb(27, 127, 158), Color.FromRgb(34, 184, 207), 0);
                btn.Foreground = Brushes.White;
                break;
        }

        btn.Click += onClick;
        return btn;
    }

    public static Border Pill(string text, string tone = "green")
    {
        var (bg, fg) = tone switch
        {
            "gold" or "warning" => ("#E5B95C2B", "#E5B95C"),
            "red" or "danger" => ("#F871712B", "#F87171"),
            "teal" or "info" => ("#22B8CF2B", "#22B8CF"),
            "violet" => ("#A78BFA2B", "#A78BFA"),
            _ => ("#22C55E2B", "#22C55E")
        };
        return new Border
        {
            Background = Hex(bg),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 3, 9, 3),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new TextBlock { Text = text, Foreground = Hex(fg), FontSize = 10.5, FontWeight = FontWeights.Bold }
        };
    }

    public static TextBox StyledInput(string initial = "", string placeholder = "")
    {
        var tb = new TextBox
        {
            Text = initial,
            Padding = new Thickness(10, 7, 10, 7),
            FontSize = 13,
            BorderThickness = new Thickness(1),
            Tag = placeholder
        };
        tb.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
        tb.SetResourceReference(Control.ForegroundProperty, "FgHeading");
        tb.SetResourceReference(Control.BorderBrushProperty, "BorderSubtle");
        return tb;
    }

    public static StackPanel LabeledField(string label, UIElement control)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 10) };
        var lbl = new TextBlock { Text = label.ToUpperInvariant(), FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");
        sp.Children.Add(lbl);
        sp.Children.Add(control);
        return sp;
    }

    private readonly record struct UniformGridShort(int R, int C);
}
