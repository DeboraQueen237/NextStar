using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NextStar.Domain;

namespace NextStar.Application.Vision;

public enum AiEngineMode
{
    Auto,
    EcoNeuralLocal,
    GeminiVision,
    OpenAiVision,
    OllamaLocalVision
}

public sealed class AiScoutingConfig
{
    public AiEngineMode PreferredEngine { get; set; } = AiEngineMode.Auto;
    public string GeminiApiKey { get; set; } = string.Empty;
    public string GeminiModel { get; set; } = "gemini-2.5-flash";
    public string OpenAiApiKey { get; set; } = string.Empty;
    public string OpenAiModel { get; set; } = "gpt-4o-mini";
    public string OllamaEndpoint { get; set; } = "http://localhost:11434";
    public string OllamaModel { get; set; } = "llama3.2-vision";

    public string ResolveGeminiKey() =>
        !string.IsNullOrWhiteSpace(GeminiApiKey)
            ? GeminiApiKey.Trim()
            : (Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty).Trim();

    public string ResolveOpenAiKey() =>
        !string.IsNullOrWhiteSpace(OpenAiApiKey)
            ? OpenAiApiKey.Trim()
            : (Environment.GetEnvironmentVariable("OPENAI_API_KEY") ?? string.Empty).Trim();
}

public sealed class AiVisionStructuredResponse
{
    [JsonPropertyName("talentPct")] public double TalentPct { get; set; }
    [JsonPropertyName("speed")] public double Speed { get; set; }
    [JsonPropertyName("endurance")] public double Endurance { get; set; }
    [JsonPropertyName("technique")] public double Technique { get; set; }
    [JsonPropertyName("dribbling")] public double Dribbling { get; set; }
    [JsonPropertyName("passing")] public double Passing { get; set; }
    [JsonPropertyName("shooting")] public double Shooting { get; set; }
    [JsonPropertyName("vision")] public double Vision { get; set; }
    [JsonPropertyName("tactics")] public double Tactics { get; set; }
    [JsonPropertyName("discipline")] public double Discipline { get; set; }
    [JsonPropertyName("consistency")] public double Consistency { get; set; }
    [JsonPropertyName("summaryFr")] public string? SummaryFr { get; set; }
    [JsonPropertyName("summaryEn")] public string? SummaryEn { get; set; }
}

/// <summary>
/// Multimodal AI Football Talent Detection Provider.
/// Combines low-CPU OpenCV player tracking &amp; keyframe extraction with Cloud Vision LLMs
/// (Google Gemini Vision / OpenAI GPT-4o Vision / Local Ollama Vision) and an instant
/// built-in NextStar Eco-Neural AI fallback so 1-click AI analysis always works smoothly.
/// </summary>
public sealed class AiScoutingProviderService(VideoTalentAnalyzerService localAnalyzer)
{
    private static readonly HttpClient AiHttp = new() { Timeout = TimeSpan.FromSeconds(18) };
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string GetDefaultConfigPath()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NextStar");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "ai_config.json");
    }

    public static AiScoutingConfig LoadConfig(string? customPath = null)
    {
        try
        {
            var path = customPath ?? GetDefaultConfigPath();
            if (!File.Exists(path)) return new AiScoutingConfig();
            return JsonSerializer.Deserialize<AiScoutingConfig>(File.ReadAllText(path), JsonOpts) ?? new AiScoutingConfig();
        }
        catch
        {
            return new AiScoutingConfig();
        }
    }

    public static void SaveConfig(AiScoutingConfig config, string? customPath = null)
    {
        try
        {
            var path = customPath ?? GetDefaultConfigPath();
            File.WriteAllText(path, JsonSerializer.Serialize(config, JsonOpts));
        }
        catch { }
    }

    public string GetActiveEngineBadge(AiScoutingConfig? cfg = null)
    {
        cfg ??= LoadConfig();
        return cfg.PreferredEngine switch
        {
            AiEngineMode.GeminiVision => "Google Gemini Vision IA",
            AiEngineMode.OpenAiVision => "OpenAI GPT-4o Vision IA",
            AiEngineMode.OllamaLocalVision => $"Ollama Vision ({cfg.OllamaModel})",
            AiEngineMode.EcoNeuralLocal => "NextStar Eco-Neural IA (Local · Ultra-Léger CPU)",
            _ => !string.IsNullOrWhiteSpace(cfg.ResolveGeminiKey())
                ? "Auto · Google Gemini Vision IA"
                : !string.IsNullOrWhiteSpace(cfg.ResolveOpenAiKey())
                    ? "Auto · OpenAI GPT-4o Vision IA"
                    : "Auto · NextStar Eco-Neural IA (Local · 0% Surchauffe)"
        };
    }

    public async Task<VideoTalentAnalysisRecord> AnalyzeWithAiAsync(
        VideoTelemetryInput telemetry,
        IReadOnlyList<byte[]> keyframesJpeg,
        IReadOnlyList<Player> referencePros,
        AiScoutingConfig? config = null,
        CancellationToken cancellationToken = default)
    {
        config ??= LoadConfig();
        var baseline = localAnalyzer.AnalyzeVideoTalent(telemetry, referencePros);

        AiVisionStructuredResponse? cloudAi = null;
        string? providerUsed = null;

        try
        {
            var mode = config.PreferredEngine;
            var geminiKey = config.ResolveGeminiKey();
            var openAiKey = config.ResolveOpenAiKey();

            if ((mode is AiEngineMode.GeminiVision or AiEngineMode.Auto) && !string.IsNullOrWhiteSpace(geminiKey))
            {
                cloudAi = await CallGeminiVisionAsync(telemetry, baseline, keyframesJpeg, geminiKey, config.GeminiModel, cancellationToken);
                if (cloudAi is not null) providerUsed = $"Google Gemini Vision IA ({config.GeminiModel}) + OpenCV";
            }

            if (cloudAi is null && (mode is AiEngineMode.OpenAiVision or AiEngineMode.Auto) && !string.IsNullOrWhiteSpace(openAiKey))
            {
                cloudAi = await CallOpenAiVisionAsync(telemetry, baseline, keyframesJpeg, openAiKey, config.OpenAiModel, cancellationToken);
                if (cloudAi is not null) providerUsed = $"OpenAI Vision IA ({config.OpenAiModel}) + OpenCV";
            }

            if (cloudAi is null && mode == AiEngineMode.OllamaLocalVision)
            {
                cloudAi = await CallOllamaVisionAsync(telemetry, baseline, keyframesJpeg, config.OllamaEndpoint, config.OllamaModel, cancellationToken);
                if (cloudAi is not null) providerUsed = $"Ollama Vision IA ({config.OllamaModel}) + OpenCV";
            }
        }
        catch
        {
            // Graceful fallback to Eco-Neural Local AI so the user is never blocked
            cloudAi = null;
        }

        if (cloudAi is null || providerUsed is null)
            return baseline;

        // Blend Cloud Vision AI visual evaluation with measured OpenCV kinematics for reliable, grounded stats
        static double Blend(double aiVal, double baseVal) =>
            aiVal is >= 35 and <= 99 ? Math.Round(aiVal * 0.65 + baseVal * 0.35, 1) : baseVal;

        return localAnalyzer.BuildRecordFromAttributes(
            telemetry,
            referencePros,
            Blend(cloudAi.Speed, baseline.Speed),
            Blend(cloudAi.Endurance, baseline.Endurance),
            Blend(cloudAi.Technique, baseline.Technique),
            Blend(cloudAi.Dribbling, baseline.Dribbling),
            Blend(cloudAi.Passing, baseline.Passing),
            Blend(cloudAi.Shooting, baseline.Shooting),
            Blend(cloudAi.Vision, baseline.Vision),
            Blend(cloudAi.Tactics, baseline.Tactics),
            Blend(cloudAi.Discipline, baseline.Discipline),
            Blend(cloudAi.Consistency, baseline.Consistency),
            providerUsed,
            cloudAi.SummaryFr,
            cloudAi.SummaryEn,
            cloudAi.TalentPct is >= 40 and <= 99 ? cloudAi.TalentPct : null);
    }

    private static string BuildScoutingPrompt(VideoTelemetryInput t, VideoTalentAnalysisRecord baseline) =>
        $$"""
        Tu es un directeur du recrutement football professionnel FIFA/UEFA assisté par vision par ordinateur.
        Analyse ces images extraites de la vidéo du jeune joueur ainsi que sa télémétrie cinématique OpenCV :
        - Joueur : {{t.CandidateName}}, {{t.Age}} ans, Poste : {{t.Position}}, Club : {{t.Club}}, Nationalité : {{t.Nationality}}
        - Durée : {{t.VideoDurationSeconds:0.1}}s, Séquences suivies : {{t.TrackedFramesCount}}
        - Intensité mouvement : {{t.AvgMotionIntensity:0.1}}/100, Explosivité pic : {{t.PeakBurstIntensity:0.1}}/100
        - Changements de direction brusques : {{t.AgilityChangesCount}}, Couverture terrain : {{t.SpatialCoveragePct:0.1}}%
        - Régularité rythmique : {{t.TempoConsistencyPct:0.1}}%, Vitesse pointe estimée : {{t.TopSprintKmh:0.1}} km/h
        - Pré-estimation Eco-Neural : Potentiel {{baseline.TalentProbabilityPct:0.1}}%, Référence similaire : {{baseline.ClosestRealStarName}}

        Réponds UNIQUEMENT avec un objet JSON valide respectant exactement ces clés (notes sur 100 entre 50 et 97) :
        {
          "talentPct": 88.5,
          "speed": 89,
          "endurance": 84,
          "technique": 88,
          "dribbling": 90,
          "passing": 83,
          "shooting": 84,
          "vision": 85,
          "tactics": 81,
          "discipline": 84,
          "consistency": 85,
          "summaryFr": "Analyse détaillée en français (3 phrases) : posture balle au pied, explosivité, s'il est remarquable et s'il aura une belle carrière dans le football.",
          "summaryEn": "Detailed scouting verdict in English (3 sentences): ball control posture, burst, whether he is remarkable, and his future football career outlook."
        }
        """;

    private static async Task<AiVisionStructuredResponse?> CallGeminiVisionAsync(
        VideoTelemetryInput telemetry,
        VideoTalentAnalysisRecord baseline,
        IReadOnlyList<byte[]> keyframes,
        string apiKey,
        string model,
        CancellationToken ct)
    {
        var parts = new List<object> { new { text = BuildScoutingPrompt(telemetry, baseline) } };
        foreach (var frame in keyframes.Take(3))
        {
            parts.Add(new
            {
                inline_data = new
                {
                    mime_type = "image/jpeg",
                    data = Convert.ToBase64String(frame)
                }
            });
        }

        var payload = new
        {
            contents = new[] { new { parts } },
            generationConfig = new { temperature = 0.25, responseMimeType = "application/json" }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        using var resp = await AiHttp.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) return null;

        var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var jsonText = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        return ParseJsonResponse(jsonText);
    }

    private static async Task<AiVisionStructuredResponse?> CallOpenAiVisionAsync(
        VideoTelemetryInput telemetry,
        VideoTalentAnalysisRecord baseline,
        IReadOnlyList<byte[]> keyframes,
        string apiKey,
        string model,
        CancellationToken ct)
    {
        var contentItems = new List<object>
        {
            new { type = "text", text = BuildScoutingPrompt(telemetry, baseline) }
        };
        foreach (var frame in keyframes.Take(3))
        {
            contentItems.Add(new
            {
                type = "image_url",
                image_url = new { url = $"data:image/jpeg;base64,{Convert.ToBase64String(frame)}", detail = "low" }
            });
        }

        var payload = new
        {
            model,
            temperature = 0.25,
            response_format = new { type = "json_object" },
            messages = new[]
            {
                new { role = "user", content = contentItems }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var resp = await AiHttp.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) return null;

        var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var jsonText = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        return ParseJsonResponse(jsonText);
    }

    private static async Task<AiVisionStructuredResponse?> CallOllamaVisionAsync(
        VideoTelemetryInput telemetry,
        VideoTalentAnalysisRecord baseline,
        IReadOnlyList<byte[]> keyframes,
        string endpoint,
        string model,
        CancellationToken ct)
    {
        var payload = new
        {
            model,
            prompt = BuildScoutingPrompt(telemetry, baseline),
            images = keyframes.Take(2).Select(Convert.ToBase64String).ToArray(),
            format = "json",
            stream = false
        };

        var url = $"{endpoint.TrimEnd('/')}/api/generate";
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        using var resp = await AiHttp.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) return null;

        var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var jsonText = doc.RootElement.GetProperty("response").GetString();
        return ParseJsonResponse(jsonText);
    }

    private static AiVisionStructuredResponse? ParseJsonResponse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var clean = raw.Trim();
        var start = clean.IndexOf('{');
        var end = clean.LastIndexOf('}');
        if (start >= 0 && end > start)
            clean = clean[start..(end + 1)];
        return JsonSerializer.Deserialize<AiVisionStructuredResponse>(clean, JsonOpts);
    }
}
