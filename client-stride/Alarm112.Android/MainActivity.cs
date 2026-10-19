using Android.App;
using Android.OS;
using Alarm112.Android.Ads;
using Stride.Engine;
using Stride.Games;
using Stride.Starter;
using System.Runtime.Versioning;
using Ump = Xamarin.Google.UserMesssagingPlatform;

namespace Alarm112.Android;

/// <summary>
/// Android Activity launcher.
/// Target: net10.0-android (requires .NET Android workload: `dotnet workload install android`)
/// Graphics: Vulkan preferred, OpenGL ES 3.0 fallback (configured in Stride project settings)
/// Orientation: portrait locked (AndroidManifest.xml → screenOrientation="portrait")
/// </summary>
[Activity(
    Label = "112: Centrum Alarmowe",
    MainLauncher = true,
    Icon = "@drawable/ic_launcher",
    Theme = "@style/AppTheme",
    ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation
                         | global::Android.Content.PM.ConfigChanges.ScreenSize
                         | global::Android.Content.PM.ConfigChanges.KeyboardHidden,
    ScreenOrientation = global::Android.Content.PM.ScreenOrientation.Portrait)]
[SupportedOSPlatform("android21.0")]
public class MainActivity : StrideActivity
{
    private Ump.IConsentInformation? _consentInformation;
    private RewardedAdCoordinator? _rewardedAds;

    public static MainActivity? Current { get; private set; }

    /// <summary>
    /// True only after UMP has completed its current launch flow. The rewarded presenter
    /// checks this gate again immediately before creating a server-side attempt.
    /// </summary>
    public bool CanRequestAds { get; private set; }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Current = this;
        _rewardedAds = new RewardedAdCoordinator(this, "https://api.centrumalarmowe.gbcom.pl");

        // Mobile-specific: keep screen on during active session
        Window?.AddFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);

        RequestConsentForThisLaunch();
    }

    /// <summary>
    /// Refreshes consent on every launch and presents the UMP form when Google requires it.
    /// This method only resolves UMP consent. Rewarded Ads are initialized lazily after
    /// the player explicitly requests protected content.
    /// </summary>
    private void RequestConsentForThisLaunch()
    {
        CanRequestAds = false;
        _consentInformation = Ump.UserMessagingPlatform.GetConsentInformation(this);

        var parameters = new Ump.ConsentRequestParameters.Builder()
            .SetTagForUnderAgeOfConsent(false)
            .Build();

        _consentInformation.RequestConsentInfoUpdate(
            this,
            parameters,
            new ConsentInfoUpdatedListener(() =>
            {
                Ump.UserMessagingPlatform.LoadAndShowConsentFormIfRequired(
                    this,
                    new ConsentFormDismissedListener(_ =>
                    {
                        CanRequestAds = _consentInformation?.CanRequestAds() == true;
                    }));
            }),
            new ConsentInfoUpdateFailedListener(_ => CanRequestAds = false));
    }

    /// <summary>
    /// Intended for the future visible "Prywatność" entry point in game settings.
    /// It is harmless when UMP has not yet completed initialization.
    /// </summary>
    public void ShowPrivacyOptions()
    {
        if (_consentInformation is null)
        {
            return;
        }

        Ump.UserMessagingPlatform.ShowPrivacyOptionsForm(
            this,
            new ConsentFormDismissedListener(_ =>
            {
                CanRequestAds = _consentInformation.CanRequestAds();
            }));
    }

    /// <summary>
    /// Shows one server-authorized Rewarded Ad. The server creates the opaque custom data,
    /// the client only reports the SDK callback, and access is returned only after SSV.
    /// The method is intentionally unavailable until UMP grants ad requests.
    /// </summary>
    public Task<RewardedAdResult> ShowRewardedAdAsync(
        string contentKey,
        string anonymousInstallationId,
        CancellationToken cancellationToken = default) =>
        _rewardedAds is not null && CanRequestAds
            ? _rewardedAds.ShowAsync(contentKey, anonymousInstallationId, GetConsentPayload(), cancellationToken)
            : Task.FromResult(RewardedAdResult.Disabled("consent_not_ready"));

    private object GetConsentPayload() => new
    {
        isConsentResolved = CanRequestAds,
        canRequestAds = CanRequestAds,
        canRequestPersonalizedAds = false,
        canRequestNonPersonalizedAds = CanRequestAds,
        isPrivacyOptionsRequired = _consentInformation?.PrivacyOptionsRequirementStatus?.ToString()
            ?.Equals("REQUIRED", StringComparison.OrdinalIgnoreCase) == true,
        consentStatus = CanRequestAds ? "GrantedNonPersonalized" : "Unknown",
        cmpProvider = "Google UMP",
        lastConsentUpdateUtc = DateTimeOffset.UtcNow
    };

    protected override void OnDestroy()
    {
        _rewardedAds?.Dispose();
        _rewardedAds = null;
        if (ReferenceEquals(Current, this)) Current = null;
        base.OnDestroy();
    }

    private sealed class ConsentInfoUpdatedListener : Java.Lang.Object,
        Ump.IConsentInformationOnConsentInfoUpdateSuccessListener
    {
        private readonly Action _onSuccess;

        public ConsentInfoUpdatedListener(Action onSuccess) => _onSuccess = onSuccess;

        public void OnConsentInfoUpdateSuccess() => _onSuccess();
    }

    private sealed class ConsentInfoUpdateFailedListener : Java.Lang.Object,
        Ump.IConsentInformationOnConsentInfoUpdateFailureListener
    {
        private readonly Action<Ump.FormError> _onFailure;

        public ConsentInfoUpdateFailedListener(Action<Ump.FormError> onFailure) => _onFailure = onFailure;

        public void OnConsentInfoUpdateFailure(Ump.FormError error) => _onFailure(error);
    }

    private sealed class ConsentFormDismissedListener : Java.Lang.Object,
        Ump.IConsentFormOnConsentFormDismissedListener
    {
        private readonly Action<Ump.FormError?> _onDismissed;

        public ConsentFormDismissedListener(Action<Ump.FormError?> onDismissed) => _onDismissed = onDismissed;

        public void OnConsentFormDismissed(Ump.FormError? error) => _onDismissed(error);
    }
}
