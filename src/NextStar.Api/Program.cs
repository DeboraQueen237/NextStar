using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NextStar.Api;
using NextStar.Application.Scoring;
using NextStar.Domain;
using NextStar.Engine;
using NextStar.Infrastructure.Export;
using NextStar.Infrastructure.Persistence;
using NextStar.Infrastructure.Reports;
using NextStar.Shared;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration)
        .WriteTo.Console()
        .WriteTo.File("logs/nextstar-.log", rollingInterval: RollingInterval.Day));

builder.Services.Configure<JsonOptions>(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "data");
Directory.CreateDirectory(dataDir);
var dbPath = Path.Combine(dataDir, "nextstar.db");

builder.Services.AddDbContextFactory<NextStarDbContext>(opt =>
    opt.UseSqlite($"Data Source={dbPath}"));

var jwtKey = builder.Configuration["Jwt:Key"] ?? "NextStar-Super-Secret-Development-Key-Change-In-UserSecrets-2026!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "NextStar.Api",
            ValidAudience = "NextStar.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddSingleton<StarScoreCalculator>();
builder.Services.AddSingleton<PlayerInsightsService>();
builder.Services.AddSingleton<PlayerStore>();
builder.Services.AddSingleton<ArenaSimulator>();
builder.Services.AddSingleton<FormationOptimizer>();
builder.Services.AddSingleton<CoachingAcademyEngine>();
builder.Services.AddSingleton<ConstellationPdfGenerator>();
builder.Services.AddSingleton<ExcelCsvService>();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseCors();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();

// Global exception handler returning clean localized JSON
app.UseExceptionHandler(errApp => errApp.Run(async context =>
{
    context.Response.StatusCode = 500;
    context.Response.ContentType = "application/json";
    var isEn = context.Request.Headers.AcceptLanguage.ToString().StartsWith("en", StringComparison.OrdinalIgnoreCase);
    await context.Response.WriteAsJsonAsync(new
    {
        error = isEn ? "An unexpected server error occurred." : "Une erreur interne inattendue est survenue."
    });
}));

if (app.Environment.IsDevelopment()) app.MapOpenApi();

// Health
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "NextStar API",
    database = "SQLite",
    timestamp = DateTimeOffset.UtcNow
}));

// Auth JWT
app.MapPost("/api/auth/login", (AuthLoginRequest req, PlayerStore store) =>
{
    var user = store.Authenticate(req.Email, req.Password);
    if (user is null) return Results.Unauthorized();

    var claims = new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.DisplayName),
        new Claim(ClaimTypes.Email, user.Email),
        new Claim(ClaimTypes.Role, user.Role.ToString())
    };
    var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)), SecurityAlgorithms.HmacSha256);
    var token = new JwtSecurityToken("NextStar.Api", "NextStar.Client", claims, expires: DateTime.UtcNow.AddHours(8), signingCredentials: creds);
    var encoded = new JwtSecurityTokenHandler().WriteToken(token);

    return Results.Ok(new AuthResponse(encoded, user.DisplayName, user.Email, user.Role.ToString(), user.Language, user.Theme));
});

// Dashboard
app.MapGet("/api/dashboard", (PlayerStore store) => Results.Ok(store.Dashboard()));

// Players CRUD + Duplicates + Soft Delete / Restore
app.MapGet("/api/players", (string? query, string? position, string? status, bool? includeDeleted, PlayerStore store) =>
    Results.Ok(store.Search(query, position, status, includeDeleted ?? false)));

app.MapGet("/api/players/duplicates", (string firstName, string lastName, DateOnly birthDate, PlayerStore store) =>
    Results.Ok(store.CheckDuplicates(firstName, lastName, birthDate)));

app.MapGet("/api/players/{id:guid}", (Guid id, PlayerStore store) =>
    store.DetailById(id) is { } detail ? Results.Ok(detail) : Results.NotFound());

app.MapPost("/api/players", (CreatePlayerRequest request, PlayerStore store) =>
{
    var result = store.Create(request);
    return result.IsValid
        ? Results.Created($"/api/players/{result.Player!.Id}", result.Player)
        : Results.ValidationProblem(result.Errors!);
});

app.MapPut("/api/players/{id:guid}", (Guid id, UpdatePlayerRequest request, PlayerStore store) =>
{
    var result = store.Update(id, request);
    return result.IsValid ? Results.Ok(result.Detail) : Results.ValidationProblem(result.Errors!);
});

app.MapDelete("/api/players/{id:guid}", (Guid id, PlayerStore store) =>
    store.Archive(id) ? Results.NoContent() : Results.NotFound());

app.MapPost("/api/players/{id:guid}/restore", (Guid id, PlayerStore store) =>
    store.Restore(id) ? Results.Ok(new { restored = true }) : Results.NotFound());

// Evaluations & Career Timeline
app.MapPost("/api/players/{id:guid}/evaluations", (Guid id, CreateEvaluationRequest request, PlayerStore store) =>
    store.AddEvaluation(id, request) is { } result ? Results.Ok(result) : Results.NotFound());

app.MapPost("/api/players/{id:guid}/careers", (Guid id, CreateCareerEntryRequest request, PlayerStore store) =>
{
    var (detail, error) = store.AddCareer(id, request);
    return detail is not null ? Results.Ok(detail) : Results.BadRequest(new { error });
});

app.MapPost("/api/players/{id:guid}/injuries", (Guid id, CreateInjuryRequest request, PlayerStore store) =>
{
    var (detail, error) = store.AddInjury(id, request);
    return detail is not null ? Results.Ok(detail) : Results.BadRequest(new { error });
});

app.MapPost("/api/players/{id:guid}/awards", (Guid id, CreateAwardRequest request, PlayerStore store) =>
    store.AddAward(id, request) is { } detail ? Results.Ok(detail) : Results.NotFound());

// Scouting Observations
app.MapGet("/api/scouting/observations", (PlayerStore store) => Results.Ok(store.GetObservations()));
app.MapPost("/api/scouting/observations", (CreateScoutObservationRequest request, PlayerStore store) =>
    store.AddObservation(request) is { } obs ? Results.Created($"/api/scouting/observations/{obs.Id}", obs) : Results.NotFound());

// Alerts
app.MapGet("/api/alerts", (PlayerStore store) => Results.Ok(store.GetAlerts()));
app.MapPost("/api/alerts/{id:guid}/read", (Guid id, PlayerStore store) => store.MarkAlertRead(id) ? Results.Ok() : Results.NotFound());
app.MapPost("/api/alerts/read-all", (PlayerStore store) => { store.MarkAllAlertsRead(); return Results.Ok(); });

// Settings: Weight Profiles & Audit & Backup
app.MapGet("/api/settings/weights", (PlayerStore store) => Results.Ok(store.GetWeightProfiles()));
app.MapPut("/api/settings/weights/{position}", (PlayerPosition position, Dictionary<string, double> weights, PlayerStore store) =>
{
    var (ok, error) = store.SaveWeightProfile(position, weights);
    return ok ? Results.Ok(store.GetWeightProfiles()) : Results.BadRequest(new { error });
});
app.MapPost("/api/settings/weights/reset", (PlayerStore store) =>
{
    store.ResetWeightProfiles();
    return Results.Ok(store.GetWeightProfiles());
});
app.MapGet("/api/audit", (int? limit, PlayerStore store) => Results.Ok(store.GetAuditLogs(limit ?? 50)));
app.MapPost("/api/admin/backup", async (PlayerStore store, CancellationToken ct) =>
{
    var backupDir = Path.Combine(app.Environment.ContentRootPath, "backups");
    var file = await store.BackupAsync(backupDir, ct);
    return Results.Ok(new { file = Path.GetFileName(file), createdAt = DateTimeOffset.UtcNow });
});

// Reports & Exports / Imports
app.MapGet("/api/reports/constellation/{id:guid}", (Guid id, string? lang, HttpContext ctx, PlayerStore store, ConstellationPdfGenerator pdf) =>
{
    var detail = store.DetailById(id);
    if (detail is null) return Results.NotFound();
    var language = lang ?? ctx.Request.Headers.AcceptLanguage.FirstOrDefault() ?? "fr";
    var bytes = pdf.GeneratePlayerReport(detail, language);
    var safeName = detail.Player.Name.Replace(' ', '_');
    return Results.File(bytes, "application/pdf", $"NextStar_Constellation_{safeName}.pdf");
});

app.MapGet("/api/players/export/excel", (PlayerStore store, ExcelCsvService excel) =>
{
    var players = store.Search(null);
    return Results.File(excel.ExportPlayersExcel(players), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"NextStar_Players_{DateTime.UtcNow:yyyyMMdd}.xlsx");
});

app.MapGet("/api/players/export/csv", (PlayerStore store, ExcelCsvService excel) =>
{
    var players = store.Search(null);
    return Results.File(excel.ExportPlayersCsv(players), "text/csv; charset=utf-8", $"NextStar_Players_{DateTime.UtcNow:yyyyMMdd}.csv");
});

app.MapPost("/api/players/import/csv", async (HttpRequest req, PlayerStore store, ExcelCsvService excel) =>
{
    using var reader = new StreamReader(req.Body);
    var content = await reader.ReadToEndAsync();
    var (rows, parseErrors) = excel.ParsePlayersCsv(content);
    var result = store.ImportBatch(rows, parseErrors);
    return result.Committed ? Results.Ok(result) : Results.BadRequest(result);
});

// Arena Simulation, Lineup Optimization & Coaching Academy
app.MapPost("/api/arena/simulate", (SimulationRequest request, ArenaSimulator simulator) =>
{
    Enum.TryParse<TacticalStyle>(request.Style, true, out var style);
    var tactics = new TacticalInstructions(request.Pressing, request.BlockHeight, request.Tempo, style);
    var home = new ArenaTeam(request.HomeTeamName, request.HomeStrength, Math.Max(40, request.HomeStrength - 2), Math.Max(40, request.HomeStrength - 4), 78);
    var away = new ArenaTeam(request.AwayTeamName, Math.Max(40, request.AwayStrength - 1), request.AwayStrength, Math.Max(40, request.AwayStrength - 3), 74);

    var det = simulator.SimulateDetailed(home, away, tactics, request.Formation, request.Seed, request.MonteCarloRuns);
    var mc = new MonteCarloDto(
        det.MonteCarlo.Simulations,
        det.MonteCarlo.HomeWinPct,
        det.MonteCarlo.DrawPct,
        det.MonteCarlo.AwayWinPct,
        det.MonteCarlo.AvgHomeGoals,
        det.MonteCarlo.AvgAwayGoals,
        det.MonteCarlo.GoalDiffStdDev,
        det.MonteCarlo.TopScores.Select(s => new ScoreProbDto(s.Score, s.ProbabilityPct)).ToList(),
        det.MonteCarlo.Advice.Select(a => new AdviceDto(a.Code, a.TitleFr, a.TitleEn, a.ExplanationFr, a.ExplanationEn, a.RecommendedPressing, a.RecommendedBlockHeight, a.RecommendedTempo, a.RecommendedFormation)).ToList(),
        det.MonteCarlo.DisclaimerFr,
        det.MonteCarlo.DisclaimerEn);

    return Results.Ok(new SimulationDto(
        det.Match.HomeGoals,
        det.Match.AwayGoals,
        det.Match.Possession,
        det.Match.Shots,
        det.HomeShotsOnTarget,
        det.AwayShots,
        det.AwayShotsOnTarget,
        det.Match.Chances,
        det.HomeXg,
        det.AwayXg,
        det.PassAccuracy,
        det.Match.Seed,
        det.MonteCarlo.DisclaimerFr,
        det.Match.Events.Select(x => new MatchEventDto(x.Minute, x.Team, x.Type, x.Description, x.PitchX, x.PitchY)).ToList(),
        mc));
});

app.MapGet("/api/arena/coaching/scenarios", () => Results.Ok(CoachingAcademyEngine.Scenarios));
app.MapGet("/api/arena/coaching/history", (PlayerStore store) => Results.Ok(store.GetCoachHistory()));
app.MapPost("/api/arena/coaching/evaluate", (CoachingDecision decision, CoachingAcademyEngine coaching, ArenaSimulator simulator, PlayerStore store) =>
{
    var eval = coaching.Evaluate(decision, simulator);
    var sc = CoachingAcademyEngine.Scenarios.FirstOrDefault(s => s.Id == decision.ScenarioId);
    store.RecordCoachSession(new CoachSessionRecord
    {
        ScenarioId = decision.ScenarioId,
        ScenarioTitle = sc?.TitleFr ?? decision.ScenarioId,
        Score = eval.CoachScore,
        DecisionsSummary = $"{decision.Formation} · Press {decision.Instructions.Pressing}% · Bloc {decision.Instructions.BlockHeight}%",
        BadgeEarned = eval.Badge
    });
    return Results.Ok(eval);
});

app.Run();

public partial class Program;
