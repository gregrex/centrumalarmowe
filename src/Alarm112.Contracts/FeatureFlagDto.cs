namespace Alarm112.Contracts;

/// <summary>Reprezentuje jeden przełącznik feature flag ładowany z data/config/feature_flags.json.</summary>
public sealed record FeatureFlagDto(
    string Key,
    bool Value,
    string Description);
