using Android.App;
using Android.OS;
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

    /// <summary>
    /// True only after UMP has completed its current launch flow. This property is an
    /// integration gate for a future rewarded-ad presenter; it never loads an ad itself.
    /// </summary>
    public bool CanRequestAds { get; private set; }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Mobile-specific: keep screen on during active session
        Window?.AddFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);

        RequestConsentForThisLaunch();
    }

    /// <summary>
    /// Refreshes consent on every launch and presents the UMP form when Google requires it.
    /// No advertisement is initialized or requested in this method.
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
