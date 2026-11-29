using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Json;
using NextStar.Api;
using NextStar.Application.Scoring;
using NextStar.Engine;
using NextStar.Shared;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, configuration) => configuration.ReadFrom.Configuration(context.Configuration).WriteTo.Console().WriteTo.File("logs/nextstar-.log", rollingInterval: RollingInterval.Day));
builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<StarScoreCalculator>();
builder.Services.AddSingleton<PlayerStore>();
builder.Services.AddSingleton<ArenaSimulator>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseCors();
app.UseSerilogRequestLogging();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "NextStar API", timestamp = DateTimeOffset.UtcNow }));
app.MapGet("/api/dashboard", (PlayerStore store, StarScoreCalculator calculator) => Results.Ok(store.Dashboard(calculator)));
app.MapGet("/api/players", (string? query, PlayerStore store, StarScoreCalculator calculator) => Results.Ok(store.Search(query, calculator)));
app.MapGet("/api/players/{id:guid}", (Guid id, PlayerStore store, StarScoreCalculator calculator) => store.Find(id) is { } player ? Results.Ok(store.Detail(player, calculator)) : Results.NotFound());
app.MapPost("/api/players", (CreatePlayerRequest request, PlayerStore store) =>
{
    var result = store.Create(request);
    return result.IsValid ? Results.Created($"/api/players/{result.Player!.Id}", result.Player) : Results.ValidationProblem(result.Errors!);
});
app.MapPost("/api/players/{id:guid}/evaluations", (Guid id, CreateEvaluationRequest request, PlayerStore store) => store.AddEvaluation(id, request) is { } result ? Results.Ok(result) : Results.NotFound());
app.MapDelete("/api/players/{id:guid}", (Guid id, PlayerStore store) => store.Archive(id) ? Results.NoContent() : Results.NotFound());
app.MapPost("/api/arena/simulate", (SimulationRequest request, ArenaSimulator simulator) =>
{
    var result = simulator.Simulate(new ArenaTeam("NextStar XI", request.HomeStrength, Math.Max(1, request.HomeStrength - 4), Math.Max(1, request.HomeStrength - 7)), new ArenaTeam("Adversaire", Math.Max(1, request.AwayStrength - 2), request.AwayStrength, Math.Max(1, request.AwayStrength - 5)), request.Seed);
    return Results.Ok(new SimulationDto(result.HomeGoals, result.AwayGoals, result.Possession, result.Shots, result.Chances, result.Seed, "Estimation selon les hypothèses du modèle.", result.Events.Select(x => new MatchEventDto(x.Minute, x.Team, x.Type, x.Description)).ToList()));
});

app.Run();

public partial class Program;
