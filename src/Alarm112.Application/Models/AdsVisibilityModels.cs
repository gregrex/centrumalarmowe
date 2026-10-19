namespace Alarm112.Application.Models;

/// <summary>Minimalny, zaufany kontekst użytkownika dla decyzji o reklamie.</summary>
public sealed record AdsViewerContext(
    bool IsAuthenticated,
    bool IsPaidSubscriber = false,
    bool IsAdFree = false,
    string? UserType = null,
    IReadOnlyCollection<string>? Roles = null);

/// <summary>Kontekst miejsca; widoki wewnętrzne i krytyczne mogą wyłączyć reklamy.</summary>
public sealed record AdsPageContext(
    string Placement,
    bool AllowsAds = true,
    bool IsInternal = false);
