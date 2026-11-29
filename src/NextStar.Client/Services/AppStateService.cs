using Microsoft.JSInterop;
using NextStar.Domain;

namespace NextStar.Client.Services;

public sealed record ToastMessage(Guid Id, string Title, string Message, string Tone);

public sealed class AppStateService
{
    private readonly IJSRuntime js;

    public string Language { get; private set; } = "fr";
    public string Theme { get; private set; } = "dark";
    public string Workspace { get; private set; } = "Académie NextStar";
    public string UserName { get; private set; } = "Debora Queen";
    public string UserEmail { get; private set; } = "admin@nextstar.app";
    public string UserRole { get; private set; } = "Admin";
    public string? JwtToken { get; private set; }
    public bool IsApiOnline { get; set; }
    public bool IsSearchModalOpen { get; set; }
    public bool IsAlertsDrawerOpen { get; set; }
    public bool IsHelpModalOpen { get; set; }
    public bool IsProfileModalOpen { get; set; }
    public int UnreadAlertsCount { get; set; }

    public List<ToastMessage> Toasts { get; } = [];

    public event Action? OnChange;

    public AppStateService(IJSRuntime js)
    {
        this.js = js;
    }

    public bool IsEn => Language.Equals("en", StringComparison.OrdinalIgnoreCase);

    public async Task InitializeAsync()
    {
        try
        {
            var savedLang = await js.InvokeAsync<string?>("nextstarUI.getStorage", "nextstar_lang");
            var savedTheme = await js.InvokeAsync<string?>("nextstarUI.getStorage", "nextstar_theme");
            var savedWorkspace = await js.InvokeAsync<string?>("nextstarUI.getStorage", "nextstar_workspace");

            if (savedLang is "fr" or "en") Language = savedLang;
            if (savedTheme is "dark" or "light" or "system") Theme = savedTheme;
            if (!string.IsNullOrWhiteSpace(savedWorkspace)) Workspace = savedWorkspace;

            await ApplyThemeAsync();
            await ApplyLanguageAsync();
        }
        catch
        {
            // Ignore JS interop failures during initial hydration
        }
        Notify();
    }

    public async Task SetLanguageAsync(string lang)
    {
        Language = lang == "en" ? "en" : "fr";
        await ApplyLanguageAsync();
        Notify();
        ShowToast(IsEn ? "Language updated" : "Langue modifiée",
            IsEn ? "Interface switched to English." : "Interface basculée en Français.", "info");
    }

    public async Task ToggleLanguageAsync() => await SetLanguageAsync(IsEn ? "fr" : "en");

    public async Task SetThemeAsync(string theme)
    {
        Theme = theme is "light" or "dark" or "system" ? theme : "dark";
        await ApplyThemeAsync();
        Notify();
    }

    public async Task ToggleThemeAsync() => await SetThemeAsync(Theme == "dark" ? "light" : "dark");

    public async Task SetWorkspaceAsync(string workspace)
    {
        Workspace = workspace;
        try { await js.InvokeVoidAsync("nextstarUI.setStorage", "nextstar_workspace", workspace); } catch { }
        Notify();
        ShowToast(IsEn ? "Workspace switched" : "Espace actif changé", workspace, "info");
    }

    public void SetUserSession(string name, string email, string role, string? token = null)
    {
        UserName = name;
        UserEmail = email;
        UserRole = role;
        JwtToken = token;
        Notify();
    }

    public bool CanEditPlayers => UserRole is "Admin" or "Recruiter";
    public bool CanEvaluate => UserRole is "Admin" or "Recruiter" or "Coach";
    public bool CanManageAdmin => UserRole is "Admin";

    public void ShowToast(string title, string message, string tone = "success")
    {
        var toast = new ToastMessage(Guid.NewGuid(), title, message, tone);
        Toasts.Add(toast);
        Notify();
        _ = DismissLaterAsync(toast.Id);
    }

    public void DismissToast(Guid id)
    {
        Toasts.RemoveAll(x => x.Id == id);
        Notify();
    }

    private async Task DismissLaterAsync(Guid id)
    {
        await Task.Delay(4200);
        if (Toasts.RemoveAll(x => x.Id == id) > 0) Notify();
    }

    private async Task ApplyThemeAsync()
    {
        try
        {
            await js.InvokeVoidAsync("nextstarUI.setTheme", Theme);
        }
        catch { }
    }

    private async Task ApplyLanguageAsync()
    {
        try
        {
            await js.InvokeVoidAsync("nextstarUI.setLanguage", Language);
        }
        catch { }
    }

    public void Notify() => OnChange?.Invoke();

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
        PlayerPosition.FullBack => IsEn ? "FB" : "LAT",
        PlayerPosition.DefensiveMidfielder => IsEn ? "CDM" : "MDC",
        PlayerPosition.CentralMidfielder => IsEn ? "CM" : "MC",
        PlayerPosition.Winger => IsEn ? "RW" : "AIL",
        _ => IsEn ? "ST" : "BU"
    };

    public string StatusLabel(string status) => status switch
    {
        "Active" => T("Actif", "Active"),
        "Injured" => T("Blessé", "Injured"),
        "Loaned" => T("Prêté", "On Loan"),
        "Archived" => T("Archivé", "Archived"),
        _ => status
    };

    public string CategoryLabel(string cat) => cat switch
    {
        "Exceptional" or "Exceptionnel" => T("Supernova · Exceptionnel", "Supernova · Exceptional"),
        "HighPotential" => T("Très grand potentiel", "High Potential"),
        "Promising" => T("Prometteur", "Promising"),
        "ToDevelop" => T("À développer", "To Develop"),
        "ToImprove" => T("À améliorer", "To Improve"),
        _ => cat
    };

    public string ArchetypeLabel(string arch) => arch switch
    {
        "Feu follet" => T("Feu follet", "Electric Winger"),
        "Métronome" => T("Métronome", "Metronome"),
        "Mur défensif" => T("Mur défensif", "Defensive Wall"),
        "Renard des surfaces" => T("Renard des surfaces", "Box Poacher"),
        "Gant de fer" => T("Gant de fer", "Iron Glove"),
        "Moteur infatigable" => T("Moteur infatigable", "Tireless Engine"),
        "Profil polyvalent" => T("Profil polyvalent", "All-Rounder"),
        _ => arch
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
        "Arrêts" => T("Arrêts", "Shot Stopping"),
        "Jeu au pied" => T("Jeu au pied", "Kicking"),
        _ => c
    };

    public string HiddenTagLabel(string tag) => tag switch
    {
        "Sous-exploité" => T("Pépite sous-exploitée", "Undervalued Gem"),
        "Surcoté" => T("Sous-rendement match", "Below Rating Output"),
        "Aligné" => T("Rendement aligné", "Aligned Output"),
        _ => T("Données < 10 matchs", "< 10 Matches")
    };

    public string ConfidenceLabel(string conf) => conf switch
    {
        "High" => T("Confiance élevée", "High Confidence"),
        "Medium" => T("Confiance moyenne", "Medium Confidence"),
        _ => T("Confiance faible", "Low Confidence")
    };

    public string RoleLabel(string role) => role switch
    {
        "Admin" => T("Administratrice", "Administrator"),
        "Recruiter" => T("Recruteur / Scout", "Recruiter / Scout"),
        "Coach" => T("Entraîneur", "Head Coach"),
        _ => T("Lecture seule", "Read-Only")
    };

    public string NationalityFlag(string nat) => nat.ToLowerInvariant() switch
    {
        "sénégal" or "senegal" => "🇸🇳",
        "france" => "🇫🇷",
        "maroc" or "morocco" => "🇲🇦",
        "mali" => "🇲🇱",
        "cameroun" or "cameroon" => "🇨🇲",
        "brésil" or "brazil" => "🇧🇷",
        "ghana" => "🇬🇭",
        "espagne" or "spain" => "🇪🇸",
        "belgique" or "belgium" => "🇧🇪",
        "japon" or "japan" => "🇯🇵",
        "colombie" or "colombia" => "🇨🇴",
        "côte d'ivoire" => "🇨🇮",
        "nigeria" => "🇳🇬",
        "algérie" => "🇩🇿",
        "portugal" => "🇵🇹",
        "angleterre" or "england" => "🏴󠁧󠁢󠁥󠁮󠁧󠁿",
        "argentine" or "argentina" => "🇦🇷",
        _ => "🌍"
    };
}
