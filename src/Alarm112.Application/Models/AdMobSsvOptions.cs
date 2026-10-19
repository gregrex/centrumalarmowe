namespace Alarm112.Application.Models;

public sealed class AdMobSsvOptions
{
    public const string SectionName = "AdMobSsv";

    public string PublicKeyUrl { get; set; } = "https://www.gstatic.com/admob/reward/verifier-keys.json";
    public int PublicKeyCacheSeconds { get; set; } = 21_600;
    public int MaxTimestampSkewSeconds { get; set; } = 600;
}
