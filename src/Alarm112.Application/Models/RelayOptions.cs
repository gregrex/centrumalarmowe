namespace Alarm112.Application.Models;

/// <summary>Konfiguracja backendowego połączenia z AI Relay.</summary>
public sealed class RelayOptions
{
    public string BaseUrl { get; set; } = "https://serwerai1.gbcom.pl";
    public string? ApiKey { get; set; }
    public int PollIntervalSeconds { get; set; } = 2;
    public int PollTimeoutSeconds { get; set; } = 300;
    public int MaxRetries { get; set; } = 2;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
