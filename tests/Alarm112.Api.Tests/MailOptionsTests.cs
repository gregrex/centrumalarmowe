using Alarm112.AdminWeb.Mail;

namespace Alarm112.Api.Tests;

public sealed class MailOptionsTests
{
    [Fact]
    public void DisabledMailIsNotConfiguredEvenWhenValuesExist()
    {
        var options = new MailOptions
        {
            Enabled = false,
            Host = "smtp.example.test",
            Port = 465,
            Username = "sender@example.test",
            Password = "secret",
            ContactRecipient = "inbox@example.test"
        };

        Assert.False(options.IsConfigured);
    }

    [Fact]
    public void EnabledMailRequiresAllDeliveryValues()
    {
        var options = new MailOptions
        {
            Enabled = true,
            Host = "smtp.example.test",
            Port = 465,
            Username = "sender@example.test",
            Password = "secret",
            ContactRecipient = "inbox@example.test"
        };

        Assert.True(options.IsConfigured);
        options.Password = string.Empty;
        Assert.False(options.IsConfigured);
    }
}
