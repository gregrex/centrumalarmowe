using System.Text.Json;

namespace Alarm112.AdminWeb.Advertising;

/// <summary>
/// Server-side, fail-closed renderer for Google AdSense Auto Ads.
/// A publisher/client ID is not treated as a manual ad-slot ID.
/// </summary>
public static class AdSenseMarkup
{
    public static string LoadAndRender(string contentRootPath)
    {
        var candidates = new[]
        {
            Path.Combine(contentRootPath, "data", "config", "ads.settings.json"),
            Path.Combine(AppContext.BaseDirectory, "data", "config", "ads.settings.json")
        };
        var path = candidates.FirstOrDefault(File.Exists);
        return path is null ? string.Empty : Render(File.ReadAllText(path));
    }

    public static string Render(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!GetBoolean(root, "adsEnabled") ||
                !GetBoolean(root, "adSenseAutoAdsEnabled") ||
                !GetBoolean(root, "adsForAnonymousUsers") ||
                !GetBoolean(root, "cmpConfiguredForProduction"))
                return string.Empty;

            var publisherId = GetString(root, "adSensePublisherId");
            if (publisherId is null ||
                !publisherId.StartsWith("ca-pub-", StringComparison.Ordinal) ||
                publisherId.Length > 80 ||
                publisherId.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
                return string.Empty;

            return $"<script async src=\"https://pagead2.googlesyndication.com/pagead/js/adsbygoogle.js?client={publisherId}\" crossorigin=\"anonymous\"></script>";
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static bool GetBoolean(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? GetString(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
