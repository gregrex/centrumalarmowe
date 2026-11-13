using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Alarm112.Application.Interfaces;
using Alarm112.Application.Models;
using Alarm112.Application.Services;
using Alarm112.Infrastructure.Advertising;
using Alarm112.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace Alarm112.Api.Tests;

/// <summary>
/// Testy maszyny stanow monetyzacji: PENDING nigdy nie daje dostepu, zakup trzeba
/// potwierdzic u wydawcy, refund cofa uprawnienie, a weryfikacja i restore sa
/// idempotentne. Sprawdzane sa tez bramki (kill switch) i brak zaufania do klienta.
/// </summary>
public sealed class MonetizationEntitlementTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 13, 12, 0, 0, TimeSpan.Zero);
    private const string SubjectA = "player-a";
    private const string SubjectB = "player-b";
    private const string Product = "remove_ads_lifetime";
    private const string PlayProductId = "alarm112_remove_ads_lifetime";

    [Fact]
    public async Task PendingPurchase_NeverGrantsAccess()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Pending));

        var decision = await service.VerifyPurchaseAsync(Request("token-pending"));

        Assert.False(decision.HasAccess);
        Assert.Equal("purchase_pending", decision.Code);
        Assert.Equal(MonetizationPurchaseState.Pending, decision.State);
        Assert.False(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));
        Assert.Empty(await service.GetEntitlementsAsync(SubjectA));
    }

    [Fact]
    public async Task PurchasedAndAcknowledged_GrantsAdsFreeEntitlement()
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased);
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), verifier);

        var decision = await service.VerifyPurchaseAsync(Request("token-basic", "order-fixed"));

        Assert.True(decision.HasAccess);
        Assert.Equal("access_granted", decision.Code);
        Assert.Equal(EntitlementKeys.AdsFree, decision.EntitlementKey);
        Assert.Equal(MonetizationPurchaseState.Acknowledged, decision.State);
        Assert.Equal(1, verifier.AcknowledgeCalls);
        Assert.True(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));
    }

    [Fact]
    public async Task PurchasedWithoutAcknowledgement_WaitsWithoutAccess()
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased, acknowledges: false);
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), verifier);

        var decision = await service.VerifyPurchaseAsync(Request("token-ack", "order-fixed"));

        Assert.False(decision.HasAccess);
        Assert.Equal("awaiting_acknowledgement", decision.Code);
        Assert.Equal(MonetizationPurchaseState.Purchased, decision.State);
        Assert.False(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));
    }

    [Fact]
    public async Task TokenRejectedByPublisher_NeverGrantsAccess()
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased, isVerified: false, code: "signature_invalid");
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), verifier);

        var decision = await service.VerifyPurchaseAsync(Request("token-forged", "order-forged"));

        Assert.False(decision.HasAccess);
        Assert.Equal("signature_invalid", decision.Code);
        Assert.Equal(MonetizationPurchaseState.Pending, decision.State);
        Assert.False(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));
    }

    [Fact]
    public async Task RefundWithdrawsEntitlement_AndBlocksReuse()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-refund", "order-fixed"))).HasAccess);
        Assert.True(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));

        var reversed = await service.RevokePurchaseAsync(Product, "order-fixed", "refund");
        Assert.False(reversed.HasAccess);
        Assert.Equal("purchase_refunded", reversed.Code);
        Assert.Equal(MonetizationPurchaseState.Refunded, reversed.State);
        Assert.False(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));

        var reused = await service.VerifyPurchaseAsync(Request("token-refund"));
        Assert.False(reused.HasAccess);
        Assert.Equal("purchase_refunded", reused.Code);
        Assert.Empty(await service.GetEntitlementsAsync(SubjectA));
    }

    [Fact]
    public async Task RepeatedVerification_IsIdempotentWithoutDuplicates()
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased);
        var store = new InMemoryEntitlementStore();
        var service = CreateService(store, Settings(), verifier);

        var first = await service.VerifyPurchaseAsync(Request("token-twice", "order-fixed"));
        var second = await service.VerifyPurchaseAsync(Request("token-twice", "order-fixed"));

        Assert.True(first.HasAccess);
        Assert.True(second.HasAccess);
        Assert.Equal("access_granted", second.Code);
        Assert.Equal(1, verifier.VerifyCalls);
        Assert.Single(await store.ListPurchasesAsync(SubjectA));
        Assert.Single(await service.GetEntitlementsAsync(SubjectA));
    }

    [Fact]
    public async Task RestoreRepaysGrantWithoutDuplicatingEntitlements()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-restore", "order-fixed"))).HasAccess);

        var restored = await service.RestorePurchasesAsync(SubjectA, "android", ["token-restore"]);
        Assert.Single(restored);
        Assert.True(restored[0].HasAccess);
        Assert.Equal("access_restored", restored[0].Code);
        Assert.Single(await service.GetEntitlementsAsync(SubjectA));

        var stolen = await service.RestorePurchasesAsync(SubjectB, "android", ["token-restore"]);
        Assert.Equal("purchase_token_owned_by_other_subject", stolen[0].Code);
        Assert.Empty(await service.GetEntitlementsAsync(SubjectB));

        var unknown = await service.RestorePurchasesAsync(SubjectA, "android", ["token-never-seen"]);
        Assert.Equal("purchase_not_found", unknown[0].Code);
    }

    [Theory]
    [InlineData(true, true, true, "kill_switch_active")]
    [InlineData(false, false, true, "monetization_disabled")]
    [InlineData(true, false, false, "monetization_not_configured")]
    public async Task SellGuards_BlockVerificationBeforeAnyPublisherCall(
        bool enabled,
        bool killSwitch,
        bool playConfigured,
        string expectedCode)
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased);
        var service = CreateService(
            new InMemoryEntitlementStore(),
            Settings(enabled: enabled, killSwitch: killSwitch, playConfigured: playConfigured),
            verifier);

        var decision = await service.VerifyPurchaseAsync(Request("token-guard", "order-fixed"));

        Assert.False(decision.HasAccess);
        Assert.Equal(expectedCode, decision.Code);
        Assert.Equal(0, verifier.VerifyCalls);
    }

    [Fact]
    public async Task MissingPublisherVerifier_BlocksVerification()
    {
        var service = new EntitlementService(
            new FakeMonetizationConfiguration(Settings()),
            new UnavailablePurchaseVerifier(),
            new InMemoryEntitlementStore(),
            new AdjustableTimeProvider(Start));

        var decision = await service.VerifyPurchaseAsync(Request("token-no-verifier", "order-fixed"));

        Assert.False(decision.HasAccess);
        Assert.Equal("verifier_not_configured", decision.Code);
    }

    [Fact]
    public async Task RequestWithoutSubject_IsRejected()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));

        var decision = await service.VerifyPurchaseAsync(Request("token-anon", null, subject: null));

        Assert.False(decision.HasAccess);
        Assert.Equal("subject_required", decision.Code);
    }

    [Fact]
    public async Task UnknownProductAndPlatformAndMissingToken_AreRejected()
    {
        var verifier = new FakeVerifier(MonetizationPurchaseState.Purchased);
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), verifier);

        Assert.Equal("unknown_product", (await service.VerifyPurchaseAsync(Request("token-x", null, productKey: "no-such-product"))).Code);
        Assert.Equal("platform_not_supported", (await service.VerifyPurchaseAsync(Request("token-x", null, platform: "ios"))).Code);
        Assert.Equal("purchase_token_required", (await service.VerifyPurchaseAsync(Request(null))).Code);
        Assert.Equal(0, verifier.VerifyCalls);
    }

    [Fact]
    public async Task PurchaseTokenCannotBeReusedByAnotherSubject()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased, orderId: null));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-shared"))).HasAccess);

        var hijack = await service.VerifyPurchaseAsync(Request("token-shared", subject: SubjectB));

        Assert.False(hijack.HasAccess);
        Assert.Equal("purchase_token_owned_by_other_subject", hijack.Code);
        Assert.Empty(await service.GetEntitlementsAsync(SubjectB));
    }

    [Fact]
    public async Task EntitlementWithTimeWindow_ExpiresWithClock()
    {
        var clock = new AdjustableTimeProvider(Start);
        var service = CreateService(
            new InMemoryEntitlementStore(),
            Settings(durationDays: 1),
            new FakeVerifier(MonetizationPurchaseState.Purchased),
            clock);

        Assert.True((await service.VerifyPurchaseAsync(Request("token-ttl", "order-fixed"))).HasAccess);
        Assert.True(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));

        clock.Advance(TimeSpan.FromDays(2));

        Assert.False(await service.HasEntitlementAsync(SubjectA, EntitlementKeys.AdsFree));
        Assert.Empty(await service.GetEntitlementsAsync(SubjectA));
    }

    [Fact]
    public async Task Catalog_IsEmptyWhileSellingIsBlocked()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(killSwitch: true), new FakeVerifier(MonetizationPurchaseState.Purchased));

        Assert.Empty(await service.GetCatalogAsync());
    }

    [Fact]
    public async Task Catalog_ListsOnlyConfiguredProducts()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));

        var catalog = await service.GetCatalogAsync();

        Assert.Single(catalog);
        Assert.Equal(Product, catalog[0].ProductKey);
        Assert.Equal(EntitlementKeys.AdsFree, catalog[0].EntitlementKey);
    }

    [Fact]
    public async Task AdsViewer_GetsAdsFreeFromPurchaseAndStopsSeeingAds()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-ads", "order-fixed"))).HasAccess);
        var visibility = new AdsVisibilityService(new FakeAdsConfiguration(CreateAdsVisibilityConfiguration()));

        var paidViewer = await new EntitlementContextService(service).ApplyToAdsViewerAsync(
            SubjectA, new AdsViewerContext(IsAuthenticated: true));
        Assert.True(paidViewer.IsAdFree);
        Assert.False(await visibility.ShouldShowAdsAsync(paidViewer, new AdsPageContext("landing")));

        var unresolvedViewer = await new EntitlementContextService(service).ApplyToAdsViewerAsync(
            null, new AdsViewerContext(IsAuthenticated: true));
        Assert.False(unresolvedViewer.IsAdFree);
        Assert.True(await visibility.ShouldShowAdsAsync(unresolvedViewer, new AdsPageContext("landing")));
    }

    [Fact]
    public async Task RewardedAdViewer_GetsPremiumFlagFromContentEntitlement()
    {
        var service = CreateService(
            new InMemoryEntitlementStore(),
            Settings(entitlementKey: EntitlementKeys.ContentPremium),
            new FakeVerifier(MonetizationPurchaseState.Purchased));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-premium", "order-fixed"))).HasAccess);

        var viewer = await new EntitlementContextService(service).ApplyToRewardedAdViewerAsync(
            new RewardedAdViewerContext(SubjectA, "install-1", IsAuthenticated: true));

        Assert.True(viewer.IsPaidSubscriber);
        Assert.False(viewer.IsAdFree);
    }

    [Fact]
    public async Task RewardedAdViewer_WithoutIdentityRemainsFailClosed()
    {
        var service = CreateService(new InMemoryEntitlementStore(), Settings(), new FakeVerifier(MonetizationPurchaseState.Purchased));
        Assert.True((await service.VerifyPurchaseAsync(Request("token-other", "order-fixed"))).HasAccess);

        var viewer = await new EntitlementContextService(service).ApplyToRewardedAdViewerAsync(
            new RewardedAdViewerContext(null, "install-2", IsAuthenticated: false));

        Assert.False(viewer.IsPaidSubscriber);
        Assert.False(viewer.IsAdFree);
    }

    private static VerifyPurchaseRequest Request(
        string? token,
        string? orderId = null,
        string? subject = SubjectA,
        string productKey = Product,
        string platform = "android") => new(subject, productKey, platform, token, orderId);

    private static EntitlementService CreateService(
        IEntitlementStore store,
        MonetizationSettings settings,
        IPurchaseVerifier verifier,
        TimeProvider? clock = null) => new(
        new FakeMonetizationConfiguration(settings),
        verifier,
        store,
        clock ?? new AdjustableTimeProvider(Start));

    private static MonetizationSettings Settings(
        bool enabled = true,
        bool killSwitch = false,
        bool playConfigured = true,
        int durationDays = 0,
        string entitlementKey = EntitlementKeys.AdsFree,
        string? playProductId = PlayProductId) => new(
        "1.0",
        enabled,
        killSwitch,
        "pl.centrumalarmowe.alarm112",
        playConfigured,
        playConfigured,
        playConfigured,
        [new MonetizationProduct(Product, playProductId, "android", entitlementKey, durationDays, false, "19,99 zl")]);

    private static AdsConfiguration CreateAdsVisibilityConfiguration() => new(
        "test", true, "ca-pub-test", false, false, true, true,
        [], [], "pub-test",
        new AdMobPlatformConfiguration(null, null), new AdMobPlatformConfiguration(null, null),
        false, false, true, "content_access", 1, 0, 0, "test-cmp", false, true, "KeepContentLocked");

    private sealed class FakeMonetizationConfiguration(MonetizationSettings value) : IMonetizationConfigurationService
    {
        public Task<MonetizationSettings> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(value);

        public Task<bool> CanSellAsync(CancellationToken cancellationToken = default) => Task.FromResult(value.IsSellingAllowed);
    }

    private sealed class FakeVerifier(
        MonetizationPurchaseState state,
        bool isVerified = true,
        bool acknowledges = true,
        string code = "purchase_verified",
        string? orderId = "order-fixed") : IPurchaseVerifier
    {
        public int VerifyCalls { get; private set; }

        public int AcknowledgeCalls { get; private set; }

        public bool IsConfigured => true;

        public Task<PurchaseVerificationResult> VerifyAndroidPurchaseAsync(
            string playProductId,
            string purchaseToken,
            CancellationToken cancellationToken = default)
        {
            VerifyCalls++;
            return Task.FromResult(new PurchaseVerificationResult(isVerified, state, code, orderId, Start));
        }

        public Task<bool> AcknowledgeAndroidPurchaseAsync(
            string playProductId,
            string purchaseToken,
            CancellationToken cancellationToken = default)
        {
            AcknowledgeCalls++;
            return Task.FromResult(acknowledges);
        }
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _current = start;

        public override DateTimeOffset GetUtcNow() => _current;

        public void Advance(TimeSpan delta) => _current += delta;
    }

    private sealed class FakeAdsConfiguration(AdsConfiguration value) : IAdsConfigurationService
    {
        public Task<AdsConfiguration> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(value);

        public Task<bool> CanRequestAndroidRewardedAdsAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);
    }
}

/// <summary>
/// Kontrakt HTTP monetyzacji w konfiguracji bez bramy autoryzacji (RequireAuth=false):
/// katalog pozostaje zamkniety przez kill switch, a sciezki zakupu nie ufa identyfikatorowi
/// w celu zapytania. Sluzy do walidacji logiki domenowej; postawa produkcyjna jest w klasie
/// adminowej ponizej.
/// </summary>
public sealed class MonetizationEndpointTests(Alarm112ApiFactory factory) : IClassFixture<Alarm112ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Catalog_IsEmptyWhileKillSwitchIsActive()
    {
        using var response = await _client.GetAsync("/api/monetization/catalog");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.False(document.RootElement.GetProperty("canSell").GetBoolean());
        Assert.Equal(0, document.RootElement.GetProperty("products").GetArrayLength());
    }

    [Fact]
    public async Task Verify_ReturnsServiceUnavailableWithoutPublisherVerifier()
    {
        var client = MonetizationTestTokens.AuthorizedClient(factory, "player-verify");
        using var response = await client.PostAsJsonAsync("/api/monetization/purchases/verify", new
        {
            productKey = "remove_ads_lifetime",
            platform = "android",
            purchaseToken = "token-unsigned"
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousRequests_AreRejectedWithoutSubjectClaim()
    {
        using var entitlements = await _client.GetAsync("/api/monetization/entitlements");
        using var verify = await _client.PostAsJsonAsync("/api/monetization/purchases/verify", new
        {
            productKey = "remove_ads_lifetime",
            platform = "android",
            purchaseToken = "token-anonymous"
        });
        using var restore = await _client.PostAsJsonAsync("/api/monetization/purchases/restore", new
        {
            platform = "android",
            purchaseTokens = new[] { "token-anonymous" }
        });

        Assert.Equal(HttpStatusCode.Unauthorized, entitlements.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, restore.StatusCode);
        Assert.Contains("subject_required", await entitlements.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AuthenticatedEntitlements_AreEmptyWithoutVerifiedPurchase()
    {
        var client = MonetizationTestTokens.AuthorizedClient(factory, "player-empty");
        using var response = await client.GetAsync("/api/monetization/entitlements");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(0, document.RootElement.GetProperty("entitlements").GetArrayLength());
    }

    [Fact]
    public async Task VerifyAndRestore_ValidateRequestBody()
    {
        var client = MonetizationTestTokens.AuthorizedClient(factory, "player-validation");
        using var missingProduct = await client.PostAsJsonAsync("/api/monetization/purchases/verify", new
        {
            platform = "android",
            purchaseToken = "token-validation"
        });
        using var missingTokens = await client.PostAsJsonAsync("/api/monetization/purchases/restore", new
        {
            platform = "android"
        });
        using var tooManyTokens = await client.PostAsJsonAsync("/api/monetization/purchases/restore", new
        {
            platform = "android",
            purchaseTokens = Enumerable.Range(1, 51).Select(index => "token-" + index).ToArray()
        });

        Assert.Equal(HttpStatusCode.BadRequest, missingProduct.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missingTokens.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooManyTokens.StatusCode);
    }

    [Fact]
    public async Task Restore_ReportsDisabledMonetizationWithoutHttpGate()
    {
        var client = MonetizationTestTokens.AuthorizedClient(factory, "player-restore");
        using var response = await client.PostAsJsonAsync("/api/monetization/purchases/restore", new
        {
            platform = "android",
            purchaseTokens = new[] { "token-restore" }
        });
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var decisions = document.RootElement.GetProperty("decisions");

        Assert.Equal(1, decisions.GetArrayLength());
        Assert.Equal("monetization_disabled", decisions[0].GetProperty("code").GetString());
    }

}

/// <summary>
/// Testy bram produkcyjnych przy RequireAuth=true: monetyzacja nie jest na allowlicie
/// globalnej bramy, admin czyta gotowosc wydawnicza, a revoke nie tworzy nic z powietrza.
/// </summary>
public sealed class MonetizationAdminEndpointTests(Alarm112ApiFactoryWithAuth factory) : IClassFixture<Alarm112ApiFactoryWithAuth>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Readiness_RequiresAdminAndListsMissingRequirements()
    {
        using var anonymous = await _client.GetAsync("/api/admin/monetization/readiness");
        using var player = await MonetizationTestTokens.AuthorizedClient(factory, "player-readiness").GetAsync("/api/admin/monetization/readiness");

        var admin = MonetizationTestTokens.AuthorizedClient(factory, "admin-readiness", "Admin");
        using var authorized = await admin.GetAsync("/api/admin/monetization/readiness");
        authorized.EnsureSuccessStatusCode();
        var raw = await authorized.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(raw);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, player.StatusCode);
        Assert.False(document.RootElement.GetProperty("canSell").GetBoolean());
        Assert.False(document.RootElement.GetProperty("verifierConfigured").GetBoolean());
        Assert.Equal(0, document.RootElement.GetProperty("configuredProducts").GetInt32());
        Assert.Equal(2, document.RootElement.GetProperty("totalProducts").GetInt32());
        Assert.Contains("KillSwitch", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AdminRevoke_ReportsUnknownOrderWithoutCreatingAnything()
    {
        var admin = MonetizationTestTokens.AuthorizedClient(factory, "admin-revoke", "Admin");
        using var response = await admin.PostAsJsonAsync("/api/admin/monetization/purchases/revoke", new
        {
            productKey = "remove_ads_lifetime",
            orderId = "order-never-purchased",
            reason = "refund"
        });
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.False(document.RootElement.GetProperty("hasAccess").GetBoolean());
        Assert.Equal("purchase_not_found", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AdminRevoke_RequiresBothIdentifiers()
    {
        var admin = MonetizationTestTokens.AuthorizedClient(factory, "admin-revoke-ids", "Admin");
        using var response = await admin.PostAsJsonAsync("/api/admin/monetization/purchases/revoke", new
        {
            productKey = "remove_ads_lifetime"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("product_key_and_order_id_required", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Brak kont graczy (R6 OAuth2/OIDC) oznacza, iz brama autoryzacji domyka cale
    /// /api/monetization/*: anonim nie zobaczy nawet katalogu produktow.
    /// PUNKT INTEGRACJI: R6 - tozsamos gracza w JWT po zalogowaniu.
    /// </summary>
    [Fact]
    public async Task ProductionGate_KeepsMonetizationClosedWithoutPlayerIdentity()
    {
        using var catalog = await _client.GetAsync("/api/monetization/catalog");
        using var verify = await _client.PostAsJsonAsync("/api/monetization/purchases/verify", new
        {
            productKey = "remove_ads_lifetime",
            platform = "android",
            purchaseToken = "analog-device-token"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, catalog.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
        Assert.Contains("Unauthorized", await catalog.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

}

/// <summary>
/// Wspolny helper tokow JWT dla obu klas endpointowych: ten sam klucz testowy co w fabrykach,
/// zgodny z issuerem i audience z Program.cs.
/// </summary>
internal static class MonetizationTestTokens
{
    public static HttpClient AuthorizedClient(WebApplicationFactory<Alarm112.Api.Program> factory, string subject, string role = "Player")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateToken(role, subject));
        return client;
    }

    private static string GenerateToken(string role, string subject)
    {
        const string key = "test-key-exactly-32-chars-minimum!!";
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Role, role),
            new Claim(JwtRegisteredClaimNames.Sub, subject)
        };
        var token = new JwtSecurityToken(
            issuer: "Alarm112.Api",
            audience: "Alarm112.Client",
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

