using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Contracts;

namespace Alarm112.Application.Services;

public sealed class CampaignEntryService : ICampaignEntryService
{
    private readonly IContentBundleLoader _loader;

    public CampaignEntryService(IContentBundleLoader loader) => _loader = loader;

    public async Task<IReadOnlyList<CampaignChapterDto>> GetCampaignChaptersAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CampaignChapterDto> chapters = new[]
        {
            new CampaignChapterDto("chapter.01", "Rozdział 1: Śródmieście — Poranny Paraliż", "downtown_urban", 1.00, new[]
            {
                new CampaignMissionNodeDto("c1-m1", "tutorial", "completed", 0.10, 0.62, "Stłuczka na Rondzie Dmowskiego"),
                new CampaignMissionNodeDto("c1-m2", "standard", "completed", 0.28, 0.55, "Pożar w Gastronomii (Pasaż Wiecha)"),
                new CampaignMissionNodeDto("c1-m3", "boss", "active", 0.46, 0.48, "Zasłabnięcie na Stacji Metro Centrum")
            }),
            new CampaignChapterDto("chapter.02", "Rozdział 2: Dzielnica Przemysłowa — Wyciek Chemiczny", "industrial_zone", 0.60, new[]
            {
                new CampaignMissionNodeDto("c2-m1", "standard", "active", 0.15, 0.70, "Pożar Magazynu Opadów"),
                new CampaignMissionNodeDto("c2-m2", "hazmat", "locked", 0.35, 0.60, "Wyciek Amoniaku w Chłodni")
            }),
            new CampaignChapterDto("chapter.03", "Rozdział 3: Trasa Toruńska — Karambol Masowy", "highway_transit", 0.20, new[]
            {
                new CampaignMissionNodeDto("c3-m1", "epic", "locked", 0.20, 0.65, "Karambol 12 Pojazdów na Węźle"),
                new CampaignMissionNodeDto("c3-m2", "air_rescue", "locked", 0.40, 0.50, "Ewakuacja LPR na Estakadzie")
            }),
            new CampaignChapterDto("chapter.04", "Rozdział 4: Port Czerniakowski — Sztorm i Ewakuacja", "waterfront_harbor", 0.00, new[]
            {
                new CampaignMissionNodeDto("c4-m1", "water", "locked", 0.25, 0.58, "Zalanie Bulwarów & Przewrócenie Łodzi"),
                new CampaignMissionNodeDto("c4-m2", "critical", "locked", 0.50, 0.42, "Awaria Zasilania Szpitala Polowego")
            }),
            new CampaignChapterDto("chapter.05", "Rozdział 5: Sztab Kryzysowy — Stołeczny Blackout", "metropolitan_crisis", 0.00, new[]
            {
                new CampaignMissionNodeDto("c5-m1", "legendary", "locked", 0.30, 0.50, "Równoległe Awarie w 4 Strefach Miasteczka")
            })
        };

        return await Task.FromResult(chapters);
    }

    public async Task<CampaignMissionEntryDto> GetMissionEntryAsync(string? missionId, CancellationToken cancellationToken)
    {
        var json = await _loader.LoadContentAsync<MissionEntryJson>("mission-entry-flow.v1.json", cancellationToken);
        var resolved = string.IsNullOrWhiteSpace(missionId) ? json.MissionId : missionId;
        return new CampaignMissionEntryDto(
            resolved,
            $"{resolved}.title",
            json.ChapterId,
            json.EstimatedMinutes,
            json.Difficulty,
            json.RecommendedRole,
            json.WeatherPreset,
            json.TimeOfDay,
            json.StartingUnits,
            json.RiskTags,
            json.Rewards,
            json.AvailableSlots,
            json.BotFillSummary?.DefaultMode ?? "balanced");
    }

    public Task<IReadOnlyList<ProfileCosmeticDto>> GetProfileCosmeticsAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ProfileCosmeticDto> payload = new[]
        {
            new ProfileCosmeticDto("portrait.dispatcher.steel", "portrait", "common", "starter"),
            new ProfileCosmeticDto("frame.blackout.pulse", "frame", "rare", "chapter.03.complete"),
            new ProfileCosmeticDto("badge.fast_filter", "badge", "uncommon", "daily.challenge"),
            new ProfileCosmeticDto("title.city_anchor", "title", "heroic", "coop.milestone.10")
        };
        return Task.FromResult(payload);
    }

    public Task<PlayerIdentityDto> GetPlayerIdentityAsync(CancellationToken cancellationToken)
    {
        var payload = new PlayerIdentityDto(
            "player.demo.001",
            "Dispatcher Zero",
            "dispatcher",
            "portrait.dispatcher.steel",
            "frame.blackout.pulse",
            "badge.fast_filter",
            "title.city_anchor");
        return Task.FromResult(payload);
    }

    public Task<IReadOnlyList<HomeToRoundAudioDto>> GetHomeToRoundAudioAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<HomeToRoundAudioDto> payload = new[]
        {
            new HomeToRoundAudioDto("menu.home", "menu.campaign", "menu.campaign.focus", "stinger.campaign.enter"),
            new HomeToRoundAudioDto("menu.campaign", "menu.mission_entry", "menu.mission.tight", "stinger.mission.open"),
            new HomeToRoundAudioDto("menu.mission_entry", "session.round", "session.prep.rise", "stinger.round.start")
        };
        return Task.FromResult(payload);
    }
}
