using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NextStar.Application.Scoring;
using NextStar.Domain;
using NextStar.Engine;
using NextStar.Shared;

namespace NextStar.Client.Services;

public sealed class NextStarApiClient
{
    private readonly HttpClient http;
    private readonly AppStateService state;
    private readonly LocalFallbackStore fallback;
    private readonly JsonSerializerOptions jsonOptions;

    public string ApiBaseUrl { get; }

    public NextStarApiClient(HttpClient http, AppStateService state, LocalFallbackStore fallback, string apiBaseUrl)
    {
        this.http = http;
        this.state = state;
        this.fallback = fallback;
        ApiBaseUrl = apiBaseUrl.TrimEnd('/');
        jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
    {
        var req = new HttpRequestMessage(method, $"{ApiBaseUrl}{relativePath}");
        req.Headers.AcceptLanguage.ParseAdd(state.Language);
        if (!string.IsNullOrWhiteSpace(state.JwtToken))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", state.JwtToken);
        return req;
    }

    private async Task<T?> TryGetAsync<T>(string path)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, path);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            var resp = await http.SendAsync(req, cts.Token);
            if (!resp.IsSuccessStatusCode) return default;
            if (!state.IsApiOnline) { state.IsApiOnline = true; state.Notify(); }
            return await resp.Content.ReadFromJsonAsync<T>(jsonOptions);
        }
        catch
        {
            if (state.IsApiOnline) { state.IsApiOnline = false; state.Notify(); }
            return default;
        }
    }

    public async Task<DashboardDto> GetDashboardAsync()
    {
        var remote = await TryGetAsync<DashboardDto>("/api/dashboard");
        if (remote is not null)
        {
            state.UnreadAlertsCount = remote.Alerts;
            state.Notify();
            return remote;
        }
        var local = fallback.GetDashboard();
        state.UnreadAlertsCount = local.Alerts;
        state.Notify();
        return local;
    }

    public async Task<List<PlayerCardDto>> GetPlayersAsync(string? query = null, string? position = null, string? status = null, bool includeDeleted = false)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(query)) qs.Add($"query={Uri.EscapeDataString(query)}");
        if (!string.IsNullOrWhiteSpace(position)) qs.Add($"position={Uri.EscapeDataString(position)}");
        if (!string.IsNullOrWhiteSpace(status)) qs.Add($"status={Uri.EscapeDataString(status)}");
        if (includeDeleted) qs.Add("includeDeleted=true");
        var url = "/api/players" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");

        var remote = await TryGetAsync<List<PlayerCardDto>>(url);
        return remote ?? fallback.SearchPlayers(query, position, status, includeDeleted);
    }

    public async Task<PlayerDetailDto?> GetPlayerDetailAsync(Guid id)
    {
        var remote = await TryGetAsync<PlayerDetailDto>($"/api/players/{id}");
        return remote ?? fallback.GetPlayerDetail(id);
    }

    public async Task<List<DuplicateMatchDto>> CheckDuplicatesAsync(string firstName, string lastName, DateOnly birthDate)
    {
        var url = $"/api/players/duplicates?firstName={Uri.EscapeDataString(firstName)}&lastName={Uri.EscapeDataString(lastName)}&birthDate={birthDate:yyyy-MM-dd}";
        var remote = await TryGetAsync<List<DuplicateMatchDto>>(url);
        return remote ?? fallback.CheckDuplicates(firstName, lastName, birthDate);
    }

    public async Task<(PlayerCardDto? Player, string? Error)> CreatePlayerAsync(CreatePlayerRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/players");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
            {
                var created = await resp.Content.ReadFromJsonAsync<PlayerCardDto>(jsonOptions);
                return (created, null);
            }
            var body = await resp.Content.ReadAsStringAsync();
            return (null, string.IsNullOrWhiteSpace(body) ? "Validation error" : body);
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.CreatePlayer(request);
        }
    }

    public async Task<(PlayerDetailDto? Detail, string? Error)> UpdatePlayerAsync(Guid id, UpdatePlayerRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Put, $"/api/players/{id}");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
                return (await resp.Content.ReadFromJsonAsync<PlayerDetailDto>(jsonOptions), null);
            return (null, await resp.Content.ReadAsStringAsync());
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.UpdatePlayer(id, request);
        }
    }

    public async Task<bool> ArchivePlayerAsync(Guid id)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Delete, $"/api/players/{id}");
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.ArchivePlayer(id);
        }
    }

    public async Task<bool> RestorePlayerAsync(Guid id)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/players/{id}/restore");
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.RestorePlayer(id);
        }
    }

    public async Task<PlayerDetailDto?> AddEvaluationAsync(Guid id, CreateEvaluationRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/players/{id}/evaluations");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
                return await resp.Content.ReadFromJsonAsync<PlayerDetailDto>(jsonOptions);
            return null;
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.AddEvaluation(id, request);
        }
    }

    public async Task<(PlayerDetailDto? Detail, string? Error)> AddCareerAsync(Guid id, CreateCareerEntryRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/players/{id}/careers");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return (await resp.Content.ReadFromJsonAsync<PlayerDetailDto>(jsonOptions), null);
            return (null, await resp.Content.ReadAsStringAsync());
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.AddCareer(id, request);
        }
    }

    public async Task<(PlayerDetailDto? Detail, string? Error)> AddInjuryAsync(Guid id, CreateInjuryRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/players/{id}/injuries");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return (await resp.Content.ReadFromJsonAsync<PlayerDetailDto>(jsonOptions), null);
            return (null, await resp.Content.ReadAsStringAsync());
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.AddInjury(id, request);
        }
    }

    public async Task<PlayerDetailDto?> AddAwardAsync(Guid id, CreateAwardRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/players/{id}/awards");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return await resp.Content.ReadFromJsonAsync<PlayerDetailDto>(jsonOptions);
            return null;
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.AddAward(id, request);
        }
    }

    public async Task<List<ScoutObservationDto>> GetObservationsAsync()
    {
        var remote = await TryGetAsync<List<ScoutObservationDto>>("/api/scouting/observations");
        return remote ?? fallback.GetObservations();
    }

    public async Task<ScoutObservationDto?> AddObservationAsync(CreateScoutObservationRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/scouting/observations");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return await resp.Content.ReadFromJsonAsync<ScoutObservationDto>(jsonOptions);
            return null;
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.AddObservation(request);
        }
    }

    public async Task<List<AlertDto>> GetAlertsAsync()
    {
        var remote = await TryGetAsync<List<AlertDto>>("/api/alerts");
        var list = remote ?? fallback.GetAlerts();
        state.UnreadAlertsCount = list.Count(a => !a.IsRead);
        state.Notify();
        return list;
    }

    public async Task MarkAlertReadAsync(Guid id)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/alerts/{id}/read");
            await http.SendAsync(req);
        }
        catch { fallback.MarkAlertRead(id); }
    }

    public async Task MarkAllAlertsReadAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/alerts/read-all");
            await http.SendAsync(req);
        }
        catch { fallback.MarkAllAlertsRead(); }
        state.UnreadAlertsCount = 0;
        state.Notify();
    }

    public async Task<List<WeightProfileDto>> GetWeightProfilesAsync()
    {
        var remote = await TryGetAsync<List<WeightProfileDto>>("/api/settings/weights");
        return remote ?? fallback.GetWeightProfiles();
    }

    public async Task<(List<WeightProfileDto>? Profiles, string? Error)> SaveWeightProfileAsync(PlayerPosition position, Dictionary<string, double> weights)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Put, $"/api/settings/weights/{position}");
            req.Content = JsonContent.Create(weights, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return (await resp.Content.ReadFromJsonAsync<List<WeightProfileDto>>(jsonOptions), null);
            return (null, await resp.Content.ReadAsStringAsync());
        }
        catch
        {
            state.IsApiOnline = false;
            return fallback.SaveWeightProfile(position, weights);
        }
    }

    public async Task<List<WeightProfileDto>> ResetWeightProfilesAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/settings/weights/reset");
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
                return await resp.Content.ReadFromJsonAsync<List<WeightProfileDto>>(jsonOptions) ?? fallback.ResetWeights();
        }
        catch { state.IsApiOnline = false; }
        return fallback.ResetWeights();
    }

    public async Task<List<AuditLogDto>> GetAuditLogsAsync()
    {
        var remote = await TryGetAsync<List<AuditLogDto>>("/api/audit");
        return remote ?? fallback.GetAuditLogs();
    }

    public async Task<(bool Ok, string Message)> TriggerBackupAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/admin/backup");
            var resp = await http.SendAsync(req);
            if (resp.IsSuccessStatusCode)
            {
                var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
                var file = doc.TryGetProperty("file", out var f) ? f.GetString() : "nextstar-backup.db";
                return (true, file ?? "backup.db");
            }
        }
        catch { }
        return (false, state.T("API SQLite hors ligne — export JSON local disponible.", "SQLite API offline — local JSON export available."));
    }

    public async Task<SimulationDto> SimulateArenaAsync(SimulationRequest request)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/arena/simulate");
            req.Content = JsonContent.Create(request, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
            {
                var dto = await resp.Content.ReadFromJsonAsync<SimulationDto>(jsonOptions);
                if (dto is not null) return dto;
            }
        }
        catch { state.IsApiOnline = false; }
        return fallback.SimulateArena(request);
    }

    public async Task<CoachingEvaluation> EvaluateCoachingAsync(CoachingDecision decision)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/arena/coaching/evaluate");
            req.Content = JsonContent.Create(decision, options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode)
            {
                var eval = await resp.Content.ReadFromJsonAsync<CoachingEvaluation>(jsonOptions);
                if (eval is not null) return eval;
            }
        }
        catch { state.IsApiOnline = false; }
        return fallback.EvaluateCoaching(decision);
    }

    public async Task<List<CoachSessionRecord>> GetCoachHistoryAsync()
    {
        var remote = await TryGetAsync<List<CoachSessionRecord>>("/api/arena/coaching/history");
        return remote ?? fallback.GetCoachHistory();
    }

    public async Task<AuthResponse?> LoginAsync(string email, string password)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/auth/login");
            req.Content = JsonContent.Create(new AuthLoginRequest(email, password), options: jsonOptions);
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            if (resp.IsSuccessStatusCode) return await resp.Content.ReadFromJsonAsync<AuthResponse>(jsonOptions);
            return null;
        }
        catch
        {
            state.IsApiOnline = false;
            return null;
        }
    }

    public async Task<CsvImportResult> ImportCsvAsync(string csvContent)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Post, "/api/players/import/csv");
            req.Content = new StringContent(csvContent, Encoding.UTF8, "text/csv");
            var resp = await http.SendAsync(req);
            state.IsApiOnline = true;
            var res = await resp.Content.ReadFromJsonAsync<CsvImportResult>(jsonOptions);
            if (res is not null) return res;
        }
        catch { state.IsApiOnline = false; }
        return fallback.ImportCsvLocal(csvContent);
    }

    public async Task<byte[]?> DownloadConstellationPdfAsync(Guid playerId)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, $"/api/reports/constellation/{playerId}?lang={state.Language}");
            var resp = await http.SendAsync(req);
            if (resp.IsSuccessStatusCode) return await resp.Content.ReadAsByteArrayAsync();
        }
        catch { }
        return null;
    }

    public async Task<byte[]?> DownloadExcelAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, "/api/players/export/excel");
            var resp = await http.SendAsync(req);
            if (resp.IsSuccessStatusCode) return await resp.Content.ReadAsByteArrayAsync();
        }
        catch { }
        return null;
    }
}
