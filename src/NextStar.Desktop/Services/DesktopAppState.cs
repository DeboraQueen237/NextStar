using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using NextStar.Domain;

namespace NextStar.Desktop.Services;

public sealed class DesktopAppState
{
    private readonly string prefsFile;

    public string Language { get; private set; } = "fr";
    public string Theme { get; private set; } = "dark";
    public string Workspace { get; private set; } = "Académie NextStar Pro";
    public string UserName { get; private set; } = Environment.UserName;
    public string UserRole { get; private set; } = "Admin";
    public string ActiveRoute { get; private set; } = "dashboard";
    public Guid? SelectedPlayerId { get; private set; }
    public string? PendingVisionVideoPath { get; set; }
    public string? PendingVisionCandidateName { get; set; }

    public event Action? StateChanged;
    public event Action<string, string, string>? ToastRequested;

    public bool IsEn => Language.Equals("en", StringComparison.OrdinalIgnoreCase);
    public bool IsDark => Theme.Equals("dark", StringComparison.OrdinalIgnoreCase);

    public DesktopAppState()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NextStar");
        Directory.CreateDirectory(dir);
        prefsFile = Path.Combine(dir, "desktop_prefs.json");
        LoadPreferences();
    }

    public void ToggleLanguage() => SetLanguage(IsEn ? "fr" : "en");

    public void SetLanguage(string lang)
    {
        Language = lang == "en" ? "en" : "fr";
        SavePreferences();
        StateChanged?.Invoke();
        ShowToast(T("Langue modifiée", "Language Switched"), T("Interface passée en Français.", "Interface switched to English."), "info");
    }

    public void ToggleTheme(ResourceDictionary appResources) => SetTheme(IsDark ? "light" : "dark", appResources);

    public void SetTheme(string theme, ResourceDictionary appResources)
    {
        Theme = theme == "light" ? "light" : "dark";
        ApplyThemeToResources(appResources);
        SavePreferences();
        StateChanged?.Invoke();
        ShowToast(T("Thème appliqué", "Theme Updated"), IsDark ? T("Mode Sombre Constellation activé.", "Midnight Dark theme active.") : T("Mode Clair Exécutif activé.", "Executive Light theme active."), "info");
    }

    public void SetRole(string name, string role)
    {
        UserName = name;
        UserRole = role;
        StateChanged?.Invoke();
        ShowToast(T("Rôle actif", "Active Role"), $"{name} · {RoleLabel(role)}", "info");
    }

    public void SetWorkspace(string ws)
    {
        Workspace = ws;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void Navigate(string route, Guid? playerId = null)
    {
        ActiveRoute = route;
        if (playerId.HasValue) SelectedPlayerId = playerId;
        StateChanged?.Invoke();
    }

    public void LaunchVisionWithClip(string videoPath, string candidateName)
    {
        PendingVisionVideoPath = videoPath;
        PendingVisionCandidateName = candidateName;
        Navigate("vision");
    }

    public void ShowToast(string title, string message, string tone = "success") =>
        ToastRequested?.Invoke(title, message, tone);

    public bool CanEditPlayers => UserRole is "Admin" or "Recruiter";
    public bool CanEvaluate => UserRole is "Admin" or "Recruiter" or "Coach";
    public bool CanManageAdmin => UserRole is "Admin";

    public void ApplyThemeToResources(ResourceDictionary res)
    {
        static SolidColorBrush B(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            brush.Freeze();
            return brush;
        }

        if (IsDark)
        {
            res["BgWindow"] = B("#06101E");
            res["BgSurface"] = B("#09172B");
            res["BgSurface2"] = B("#0F223D");
            res["BgCard"] = B("#0C1B31");
            res["BgCardHover"] = B("#132948");
            res["BgSidebar"] = B("#050D1A");
            res["BgTopbar"] = B("#081527");
            res["FgHeading"] = B("#F3F8FD");
            res["FgPrimary"] = B("#D7E6F4");
            res["FgMuted"] = B("#84A3BD");
            res["BorderSubtle"] = B("#1C385B");
            res["AccentTeal"] = B("#22B8CF");
            res["AccentTealDeep"] = B("#1B7F9E");
            res["AccentGold"] = B("#E5B95C");
            res["AccentGreen"] = B("#22C55E");
            res["AccentRed"] = B("#F87171");
            res["AccentViolet"] = B("#A78BFA");
        }
        else
        {
            res["BgWindow"] = B("#EFF4F9");
            res["BgSurface"] = B("#F6F9FC");
            res["BgSurface2"] = B("#E6EEF5");
            res["BgCard"] = B("#FFFFFF");
            res["BgCardHover"] = B("#F3F8FC");
            res["BgSidebar"] = B("#0B1F3A");
            res["BgTopbar"] = B("#FFFFFF");
            res["FgHeading"] = B("#0B1F3A");
            res["FgPrimary"] = B("#1D3650");
            res["FgMuted"] = B("#5E788F");
            res["BorderSubtle"] = B("#D5E1EC");
            res["AccentTeal"] = B("#1B7F9E");
            res["AccentTealDeep"] = B("#125E77");
            res["AccentGold"] = B("#C99227");
            res["AccentGreen"] = B("#169B56");
            res["AccentRed"] = B("#DC4C54");
            res["AccentViolet"] = B("#7360CF");
        }
    }

    public Brush Brush(string key) => (Brush)(System.Windows.Application.Current?.Resources[key] ?? Brushes.CornflowerBlue);

    public string T(string fr, string en) => IsEn ? en : fr;

    public string PosLabel(PlayerPosition pos) => pos switch
    {
        PlayerPosition.Goalkeeper => T("Gardien", "Goalkeeper"),
        PlayerPosition.CentreBack => T("Défenseur central", "Centre-Back"),
        PlayerPosition.FullBack => T("Latéral", "Full-Back"),
        PlayerPosition.DefensiveMidfielder => T("Milieu défensif", "Defensive Mid"),
        PlayerPosition.CentralMidfielder => T("Relayeur", "Central Mid"),
        PlayerPosition.Winger => T("Ailier", "Winger"),
        _ => T("Avant-centre", "Striker")
    };

    public string PosShort(PlayerPosition pos) => pos switch
    {
        PlayerPosition.Goalkeeper => IsEn ? "GK" : "GB",
        PlayerPosition.CentreBack => IsEn ? "CB" : "DC",
        PlayerPosition.FullBack => IsEn ? "RB" : "LAT",
        PlayerPosition.DefensiveMidfielder => IsEn ? "CDM" : "MDC",
        PlayerPosition.CentralMidfielder => IsEn ? "CM" : "MC",
        PlayerPosition.Winger => IsEn ? "RW" : "AIL",
        _ => IsEn ? "ST" : "BU"
    };

    public string StatusLabel(string status) => status switch
    {
        "Active" => T("Actif", "Active"),
        "Unverified" => T("À vérifier", "Unverified"),
        "Injured" => T("Blessé / Soins", "Injured / Rehab"),
        "Loaned" => T("Prêté", "On Loan"),
        "Archived" => T("Archivé", "Archived"),
        _ => status
    };

    public string CategoryLabel(string cat) => cat switch
    {
        "Exceptional" or "Exceptionnel" => T("Supernova 90+", "Supernova 90+"),
        "HighPotential" => T("Classe Élite", "High Potential"),
        "Promising" => T("Prometteur", "Promising"),
        "ToDevelop" => T("À développer", "To Develop"),
        _ => T("En formation", "Academy")
    };

    public string ArchetypeLabel(string arch) => arch switch
    {
        "Feu follet" => T("Feu follet", "Electric Winger"),
        "Métronome" => T("Métronome", "Metronome"),
        "Mur défensif" => T("Mur défensif", "Defensive Wall"),
        "Renard des surfaces" => T("Renard des surfaces", "Box Poacher"),
        "Gant de fer" => T("Gant de fer", "Iron Glove"),
        "Moteur infatigable" => T("Moteur infatigable", "Tireless Engine"),
        _ => T("Profil complet", "Complete Profile")
    };

    public string CriterionLabel(string c) => c switch
    {
        "Vitesse" => T("Vitesse", "Pace"),
        "Endurance" => T("Endurance", "Stamina"),
        "Technique" => T("Technique", "Technique"),
        "Dribble" => T("Dribble", "Dribbling"),
        "Passe" => T("Passe", "Passing"),
        "Tir" => T("Tir", "Shooting"),
        "Vision" => T("Vision", "Vision"),
        "Tactique" => T("Tactique", "Tactics"),
        "Discipline" => T("Discipline", "Discipline"),
        "Régularité" => T("Régularité", "Consistency"),
        "Réflexes" => T("Réflexes", "Reflexes"),
        "Placement" => T("Placement", "Positioning"),
        "Sorties" => T("Sorties", "Sweeping"),
        "Arrêts" => T("Arrêts", "Saves"),
        "Jeu au pied" => T("Jeu au pied", "Kicking"),
        _ => c
    };

    public string RoleLabel(string role) => role switch
    {
        "Admin" => T("Administratrice", "Administrator"),
        "Recruiter" => T("Chef Scout", "Chief Scout"),
        "Coach" => T("Entraîneur Pro", "Head Coach"),
        _ => T("Lecture seule", "Read-Only")
    };

    public string Flag(string nat) => nat.ToLowerInvariant() switch
    {
        "espagne" or "spain" => "🇪🇸",
        "france" => "🇫🇷",
        "maroc" or "morocco" => "🇲🇦",
        "cameroun" or "cameroon" => "🇨🇲",
        "angleterre" or "england" => "🏴󠁧󠁢󠁥󠁮󠁧󠁿",
        "brésil" or "brazil" => "🇧🇷",
        "norvège" or "norway" => "🇳🇴",
        "italie" or "italy" => "🇮🇹",
        "nigeria" => "🇳🇬",
        "guinée" or "guinea" => "🇬🇳",
        "sénégal" or "senegal" => "🇸🇳",
        "côte d'ivoire" => "🇨🇮",
        "mali" => "🇲🇱",
        "portugal" => "🇵🇹",
        "argentine" => "🇦🇷",
        _ => "🌍"
    };

    private void LoadPreferences()
    {
        try
        {
            if (!File.Exists(prefsFile)) return;
            var doc = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(prefsFile));
            if (doc is null) return;
            if (doc.TryGetValue("lang", out var l) && l is "fr" or "en") Language = l;
            if (doc.TryGetValue("theme", out var t) && t is "dark" or "light") Theme = t;
            if (doc.TryGetValue("workspace", out var w) && !string.IsNullOrWhiteSpace(w)) Workspace = w;
        }
        catch { }
    }

    private void SavePreferences()
    {
        try
        {
            var json = JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["lang"] = Language,
                ["theme"] = Theme,
                ["workspace"] = Workspace
            });
            File.WriteAllText(prefsFile, json);
        }
        catch { }
    }
}
