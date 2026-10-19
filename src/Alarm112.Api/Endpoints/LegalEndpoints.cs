using Alarm112.Application.Interfaces;

namespace Alarm112.Api.Endpoints;

public static class LegalEndpoints
{
    public static WebApplication MapLegalEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/legal/readiness",
            async (ILegalComplianceService service, CancellationToken cancellationToken) =>
            {
                var settings = await service.GetAsync(cancellationToken);
                return Results.Ok(new
                {
                    settings.Version,
                    settings.LegalEntityName,
                    settings.ShortName,
                    settings.Krs,
                    settings.KrsVerified,
                    settings.OperatorRoleApproved,
                    settings.DocumentsApproved,
                    settings.IsProductionReady,
                    missingRequirements = settings.MissingProductionRequirements
                });
            })
            .RequireAuthorization("AdminOnly")
            .RequireRateLimiting("fixed");

        return app;
    }
}
