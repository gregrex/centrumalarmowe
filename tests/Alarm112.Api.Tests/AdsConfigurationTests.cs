using Alarm112.Application.Models;

namespace Alarm112.Api.Tests;

public sealed class AdsConfigurationTests
{
    [Fact]
    public void AndroidConfiguration_WithGoogleAppAndUnitIds_IsComplete()
    {
        var settings = new AdMobPlatformConfiguration(
            "ca-app-pub-8606963515245446~5759778469",
            "ca-app-pub-8606963515245446/5672148557");

        Assert.True(settings.IsComplete);
    }

    [Theory]
    [InlineData("ca-app-pub-8606963515245446~5759778469", "missing-slash")]
    [InlineData("not-an-app-id", "ca-app-pub-8606963515245446/5672148557")]
    [InlineData("", "")]
    public void AndroidConfiguration_WithInvalidIdentifiers_IsNotComplete(string appId, string adUnitId)
    {
        var settings = new AdMobPlatformConfiguration(appId, adUnitId);

        Assert.False(settings.IsComplete);
    }
}
