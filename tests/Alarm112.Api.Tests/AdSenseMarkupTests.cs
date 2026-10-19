using Alarm112.AdminWeb.Advertising;

namespace Alarm112.Api.Tests;

public sealed class AdSenseMarkupTests
{
    [Fact]
    public void Render_IsFailClosedUntilAdsAndCmpAreEnabled()
    {
        const string settings = """
            {
              "adsEnabled": true,
              "adSenseAutoAdsEnabled": true,
              "adsForAnonymousUsers": true,
              "cmpConfiguredForProduction": false,
              "adSensePublisherId": "ca-pub-8606963515245446"
            }
            """;

        Assert.Empty(AdSenseMarkup.Render(settings));
    }

    [Fact]
    public void Render_UsesPublisherClientIdForAutoAdsAndNoManualSlot()
    {
        const string settings = """
            {
              "adsEnabled": true,
              "adSenseAutoAdsEnabled": true,
              "adsForAnonymousUsers": true,
              "cmpConfiguredForProduction": true,
              "adSensePublisherId": "ca-pub-8606963515245446"
            }
            """;

        var markup = AdSenseMarkup.Render(settings);

        Assert.Contains("client=ca-pub-8606963515245446", markup);
        Assert.Contains("adsbygoogle.js", markup);
        Assert.DoesNotContain("data-ad-slot", markup);
    }

    [Theory]
    [InlineData("publisher-id")]
    [InlineData("ca-pub-<script>")]
    [InlineData("")]
    public void Render_RejectsInvalidPublisherIds(string publisherId)
    {
        var settings = $$"""
            {
              "adsEnabled": true,
              "adSenseAutoAdsEnabled": true,
              "adsForAnonymousUsers": true,
              "cmpConfiguredForProduction": true,
              "adSensePublisherId": "{{publisherId}}"
            }
            """;

        Assert.Empty(AdSenseMarkup.Render(settings));
    }
}
