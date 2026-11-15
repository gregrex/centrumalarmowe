using Alarm112.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
var configuredApiBase = builder.Configuration["ApiBaseUrl"];
var apiBase = string.IsNullOrWhiteSpace(configuredApiBase)
    ? ResolveApiBaseAddress(builder.HostEnvironment.BaseAddress)
    : new Uri(configuredApiBase, UriKind.Absolute);
builder.Services.AddHttpClient<AlarmApiClient>(client => client.BaseAddress = apiBase)
    .AddHttpMessageHandler<PlayerAuthMessageHandler>();
builder.Services.AddHttpClient<PlayerAuthClient>(client => client.BaseAddress = apiBase);
builder.Services.AddHttpClient<SessionHubClient>(client => client.BaseAddress = apiBase);
builder.Services.AddScoped<PlayerAuthState>();
builder.Services.AddTransient<PlayerAuthMessageHandler>();
await builder.Build().RunAsync();

static Uri ResolveApiBaseAddress(string appBaseAddress)
{
    var appBase = new Uri(appBaseAddress, UriKind.Absolute);
    if (appBase.Host is "localhost" or "127.0.0.1" or "::1")
        return new Uri($"{appBase.Scheme}://{appBase.Host}:5080");

    var apiHost = appBase.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
        ? $"api.{appBase.Host[4..]}"
        : $"api.{appBase.Host}";
    return new UriBuilder(appBase.Scheme, apiHost).Uri;
}
