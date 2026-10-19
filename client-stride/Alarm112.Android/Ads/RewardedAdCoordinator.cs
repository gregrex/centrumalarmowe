using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Android.App;
using Google.Android.Gms.Ads;
using Google.Ads.Mediation.Admob;
using Google.Android.Gms.Ads.Rewarded;
using System.Runtime.Versioning;

namespace Alarm112.Android.Ads;

/// <summary>
/// Native Android bridge for the server-authorized Rewarded Ads flow.
/// It never grants content locally: the client callback is telemetry only and the final
/// result is obtained from the server after AdMob SSV has been accepted.
/// </summary>
[SupportedOSPlatform("android21.0")]
public sealed class RewardedAdCoordinator(Activity activity, string apiBaseUrl) : IDisposable
{
    private const string RewardedAdUnitId = "ca-app-pub-8606963515245446/5672148557";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromSeconds(15)
    };
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    public async Task<RewardedAdResult> ShowAsync(
        string contentKey,
        string anonymousInstallationId,
        object consent,
        CancellationToken cancellationToken = default)
    {
        if (_disposed || string.IsNullOrWhiteSpace(contentKey) || string.IsNullOrWhiteSpace(anonymousInstallationId))
            return RewardedAdResult.Disabled("invalid_request");

        if (!await _gate.WaitAsync(0, cancellationToken))
            return RewardedAdResult.Disabled("rewarded_ad_in_progress");

        try
        {
            _http.DefaultRequestHeaders.Remove("X-Anonymous-Installation-Id");
            _http.DefaultRequestHeaders.TryAddWithoutValidation("X-Anonymous-Installation-Id", anonymousInstallationId);
            var attempt = await CreateAttemptAsync(contentKey, anonymousInstallationId, consent, cancellationToken);
            if (attempt is null)
                return RewardedAdResult.Disabled("server_rejected_attempt");

            MobileAds.Initialize(activity);
            var ad = await LoadAdAsync(cancellationToken);
            if (ad is null)
            {
                await PostAsync($"api/rewarded-ads/attempts/{attempt.AttemptId}/cancel", null, cancellationToken);
                return RewardedAdResult.Failed("ad_load_failed", attempt.AttemptId);
            }

            using var serverSideOptions = new ServerSideVerificationOptions.Builder()
                .SetCustomData(attempt.CustomData)
                .SetUserId(attempt.RewardUserId)
                .Build();
            ad.SetServerSideVerificationOptions(serverSideOptions);

            var earned = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var dismissed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ad.FullScreenContentCallback = new PresentationCallback(dismissed);
            ad.Show(activity, new EarnedRewardListener(() =>
            {
                earned.TrySetResult(true);
                _ = ReportClientRewardAsync(attempt.AttemptId);
            }));

            var shown = await dismissed.Task.WaitAsync(TimeSpan.FromMinutes(3), cancellationToken);
            if (!shown || !await earned.Task.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
                return RewardedAdResult.Failed("reward_not_earned", attempt.AttemptId);

            return await WaitForSsvGrantAsync(attempt, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return RewardedAdResult.Failed("cancelled", null);
        }
        catch (Exception)
        {
            // Do not expose SDK/network details to the player or logs.
            return RewardedAdResult.Failed("rewarded_ad_unavailable", null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<AttemptResponse?> CreateAttemptAsync(
        string contentKey,
        string installationId,
        object consent,
        CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(
            "api/rewarded-ads/attempts",
            new
            {
                contentKey,
                anonymousInstallationId = installationId,
                clientAppVersion = "0.1.0",
                consent
            },
            JsonOptions,
            cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
            return null;
        return await response.Content.ReadFromJsonAsync<AttemptResponse>(JsonOptions, cancellationToken);
    }

    private Task<RewardedAd?> LoadAdAsync(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<RewardedAd?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var extras = new global::Android.OS.Bundle();
        extras.PutInt("npa", 1);
        var requestBuilder = new AdRequest.Builder();
        requestBuilder.AddNetworkExtrasBundle(Java.Lang.Class.FromType(typeof(AdMobAdapter)), extras);
        using var request = requestBuilder.Build();
        RewardedAd.Load(activity, RewardedAdUnitId, request, new LoadCallback(completion));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }

    private async Task ReportClientRewardAsync(string attemptId)
    {
        try
        {
            await PostAsync($"api/rewarded-ads/attempts/{attemptId}/client-reward", null, CancellationToken.None);
        }
        catch
        {
            // SSV is authoritative; a client reporting failure must not grant access.
        }
    }

    private async Task<RewardedAdResult> WaitForSsvGrantAsync(AttemptResponse attempt, CancellationToken cancellationToken)
    {
        for (var delay = 500; delay <= 8000; delay *= 2)
        {
            await Task.Delay(delay, cancellationToken);
            using var response = await _http.GetAsync(
                $"api/rewarded-ads/attempts/{attempt.AttemptId}/status", cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK)
                continue;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
            if (document.RootElement.TryGetProperty("status", out var status) &&
                ((status.ValueKind == JsonValueKind.String && status.GetString() == "AccessGranted") ||
                 (status.ValueKind == JsonValueKind.Number && status.GetInt32() == 8)))
            {
                return RewardedAdResult.Granted(attempt.AttemptId);
            }
        }

        return RewardedAdResult.AwaitingSsv(attempt.AttemptId);
    }

    private async Task PostAsync(string path, object? body, CancellationToken cancellationToken)
    {
        using var response = body is null
            ? await _http.PostAsync(path, null, cancellationToken)
            : await _http.PostAsJsonAsync(path, body, JsonOptions, cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _http.Dispose();
        _gate.Dispose();
    }

    private sealed record AttemptResponse(
        string AttemptId,
        string CustomData,
        string RewardUserId,
        string ExpectedRewardType,
        int ExpectedRewardAmount,
        DateTimeOffset ExpiresAtUtc);

    private sealed class LoadCallback(TaskCompletionSource<RewardedAd?> completion) : RewardedAdLoadCallback
    {
        public override void OnAdLoaded(RewardedAd ad) => completion.TrySetResult(ad);
        public override void OnAdFailedToLoad(LoadAdError error) => completion.TrySetResult(null);
    }

    private sealed class EarnedRewardListener(Action onEarned) : Java.Lang.Object, IOnUserEarnedRewardListener
    {
        public void OnUserEarnedReward(IRewardItem reward) => onEarned();
    }

    private sealed class PresentationCallback(TaskCompletionSource<bool> completion) : FullScreenContentCallback
    {
        public override void OnAdDismissedFullScreenContent() => completion.TrySetResult(true);
        public override void OnAdFailedToShowFullScreenContent(AdError error) => completion.TrySetResult(false);
    }
}

public sealed record RewardedAdResult(string Status, string? AttemptId, string? Error)
{
    public static RewardedAdResult Disabled(string error) => new("Disabled", null, error);
    public static RewardedAdResult Failed(string error, string? attemptId) => new("Failed", attemptId, error);
    public static RewardedAdResult Granted(string attemptId) => new("Granted", attemptId, null);
    public static RewardedAdResult AwaitingSsv(string attemptId) => new("AwaitingSsv", attemptId, null);
}
