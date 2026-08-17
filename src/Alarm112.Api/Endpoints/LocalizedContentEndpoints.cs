using Alarm112.Api.Localization;
using Alarm112.Application.Interfaces;
using Alarm112.Contracts;

namespace Alarm112.Api.Endpoints;

public static class LocalizedContentEndpoints
{
    public static WebApplication MapLocalizedContentEndpoints(this WebApplication app)
    {
        app.MapGet("/api/localization/ui",
            async (string? lang, IUiLocalizationService svc, CancellationToken ct) =>
                Results.Ok(await svc.GetBundleAsync(lang, ct)));

        app.MapGet("/api/home-hub/localized",
            async (string? lang, IHomeFlowService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetHomeHubAsync(ct);
                var cards = payload.Cards
                    .Select(card => new LocalizedHomeCardDto(
                        card.Id,
                        card.Type,
                        card.LabelKey,
                        localizer.Translate(lang, card.LabelKey),
                        card.State,
                        card.Route))
                    .ToArray();

                return Results.Ok(new LocalizedHomeHubDto(
                    payload.DefaultScreen,
                    payload.ContinueSessionId,
                    "home.continue",
                    localizer.Translate(lang, "home.continue"),
                    "home.continue.summary.demo",
                    localizer.Translate(lang, "home.continue.summary.demo"),
                    cards));
            });

        app.MapGet("/api/campaign-chapters/localized/demo",
            async (string? lang, ICampaignEntryService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetCampaignChaptersAsync(ct);
                var localized = payload.Select(chapter => new LocalizedCampaignChapterDto(
                    chapter.ChapterId,
                    chapter.TitleKey,
                    localizer.Translate(lang, chapter.TitleKey),
                    chapter.ThemeId,
                    chapter.Progress,
                    chapter.Nodes.Select(node => new LocalizedCampaignMissionNodeDto(
                        node.MissionId,
                        node.NodeKind,
                        node.State,
                        node.X,
                        node.Y,
                        node.TitleKey,
                        localizer.Translate(lang, node.TitleKey)))
                        .ToArray()))
                    .ToArray();

                return Results.Ok(localized);
            });

        app.MapGet("/api/mission-entry/localized/demo",
            async (string? lang, string? missionId, ICampaignEntryService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetMissionEntryAsync(missionId, ct);
                return Results.Ok(new LocalizedCampaignMissionEntryDto(
                    payload.MissionId,
                    payload.TitleKey,
                    localizer.Translate(lang, payload.TitleKey),
                    payload.ChapterId,
                    localizer.Translate(lang, $"{payload.ChapterId}.title"),
                    payload.EstimatedMinutes,
                    payload.Difficulty,
                    payload.RecommendedRole,
                    localizer.TranslateRole(lang, payload.RecommendedRole),
                    payload.WeatherPreset,
                    payload.TimeOfDay,
                    payload.StartingUnits,
                    localizer.TranslateKeys(lang, payload.RiskTags),
                    payload.Rewards,
                    payload.AvailableSlots,
                    payload.DefaultBotFillMode));
            });

        app.MapGet("/api/mission-briefing/localized/demo",
            async (string? lang, string? missionId, IMissionFlowService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetMissionBriefingAsync(missionId, ct);
                var roles = payload.RecommendedRoles
                    .Select(role => new LocalizedKeyTextDto(role, localizer.TranslateRole(lang, role)))
                    .ToArray();

                return Results.Ok(new LocalizedMissionBriefingDto(
                    payload.MissionId,
                    payload.TitleKey,
                    localizer.Translate(lang, payload.TitleKey),
                    payload.Difficulty,
                    payload.EstimatedMinutes,
                    payload.WeatherPreset,
                    payload.TimeOfDay,
                    localizer.TranslateKeys(lang, payload.PrimaryObjectives),
                    localizer.TranslateKeys(lang, payload.SecondaryObjectives),
                    localizer.TranslateKeys(lang, payload.RiskTags),
                    roles,
                    payload.SuggestedUnits,
                    payload.SpeakerPortraitId,
                    payload.SpeakerLineKey,
                    localizer.Translate(lang, payload.SpeakerLineKey),
                    payload.Hotspots));
            });

        app.MapGet("/api/quickplay/bootstrap/localized",
            async (string? lang, IQuickPlayService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetBootstrapAsync(ct);
                var roles = payload.RecommendedRoles
                    .Select(role => new LocalizedKeyTextDto(role, localizer.TranslateRole(lang, role)))
                    .ToArray();

                return Results.Ok(new LocalizedQuickPlayBootstrapDto(
                    payload.ScenarioId,
                    payload.Difficulty,
                    payload.PreferredRole,
                    localizer.TranslateRole(lang, payload.PreferredRole),
                    payload.AutoFillBots,
                    payload.IncidentIds,
                    roles));
            });

        app.MapGet("/api/showcase-mission/localized/demo",
            async (string? lang, IShowcaseDemoService svc, IUiLocalizationService localizer, CancellationToken ct) =>
            {
                var payload = await svc.GetShowcaseMissionAsync(ct);
                var titleKey = $"{payload.MissionId}.title";
                var steps = payload.Steps.Select(step =>
                {
                    var beat = step.Title;
                    var stepTitleKey = $"showcase.step.{beat}.title";
                    return new LocalizedShowcaseMissionStepDto(
                        step.StepId,
                        stepTitleKey,
                        localizer.Translate(lang, stepTitleKey),
                        step.Description,
                        localizer.Translate(lang, step.Description),
                        step.Order,
                        step.IsMandatory);
                }).ToArray();

                return Results.Ok(new LocalizedShowcaseMissionDto(
                    payload.MissionId,
                    titleKey,
                    localizer.Translate(lang, titleKey),
                    payload.RecommendedRole,
                    localizer.TranslateRole(lang, payload.RecommendedRole),
                    payload.EstimatedDurationSeconds,
                    steps));
            });

        return app;
    }
}
