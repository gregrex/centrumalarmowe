using Foundation;
using Stride.Engine;
using UIKit;

namespace Alarm112.iOS;

/// <summary>
/// iOS AppDelegate launcher.
/// Target: net10.0-ios (requires .NET iOS workload: `dotnet workload install ios` on macOS)
/// Graphics: Metal (only Metal is supported on iOS in Stride 4.x)
/// Orientation: Portrait locked (Info.plist → UISupportedInterfaceOrientations)
/// 
/// NOTE: iOS builds require a macOS host with Xcode. 
///       Cross-compile from Windows using: dotnet build -r ios-arm64 with remote Mac.
/// </summary>
[Register("AppDelegate")]
public class AppDelegate : UIApplicationDelegate
{
    private Stride.Engine.Game? _game;

    public override bool FinishedLaunching(UIApplication app, NSDictionary? options)
    {
        _game = new Stride.Engine.Game();

        // Keep screen on during active session (mirrors Android KeepScreenOn)
        UIApplication.SharedApplication.IdleTimerDisabled = true;
        return true;
    }

    public override void WillTerminate(UIApplication application)
    {
        _game?.Dispose();
    }
}

internal static class Program
{
    static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
