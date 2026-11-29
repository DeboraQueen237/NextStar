using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NextStar.Client;
using NextStar.Client.Services;
using NextStar.Engine;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5234";

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddSingleton<LocalFallbackStore>();
builder.Services.AddSingleton<FormationOptimizer>();
builder.Services.AddSingleton<ArenaSimulator>();
builder.Services.AddSingleton<CoachingAcademyEngine>();
builder.Services.AddScoped<AppStateService>();
builder.Services.AddScoped(sp => new NextStarApiClient(
    sp.GetRequiredService<HttpClient>(),
    sp.GetRequiredService<AppStateService>(),
    sp.GetRequiredService<LocalFallbackStore>(),
    apiBaseUrl));
builder.Services.AddSingleton<DemoDataService>();

await builder.Build().RunAsync();
