namespace Alarm112.Application.Models;

/// <summary>
/// Describes one CMS-managed content entity: the admin-facing entity name, the bundle key
/// tracked in the workflow store and the checked-in source file used for the baseline.
/// </summary>
public sealed record AdminContentBundleDefinition(
    string Entity,
    string BundleKey,
    string SourceRelativePath,
    bool IsScenario);