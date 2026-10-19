using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Alarm112.AdminWeb.Mail;

public sealed class SmtpContactMailSender(
    IOptions<MailOptions> options,
    ILogger<SmtpContactMailSender> logger) : IContactMailSender
{
    private readonly MailOptions _options = options.Value;

    public bool Enabled => _options.Enabled;
    public bool IsConfigured => _options.IsConfigured;

    public async Task SendAsync(
        string name,
        string email,
        string? company,
        string message,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("SMTP mail configuration is incomplete.");

        using var mail = new MailMessage
        {
            From = new MailAddress(string.IsNullOrWhiteSpace(_options.From) ? _options.Username : _options.From),
            Subject = $"Centrum Alarmowe — zapytanie demo od {name}",
            Body = $"Imię i nazwisko: {name}\nE-mail: {email}\nFirma: {company ?? "—"}\n\n{message}",
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(_options.ContactRecipient));
        mail.ReplyToList.Add(new MailAddress(email, name));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_options.Username, _options.Password),
            Timeout = 10_000
        };

        await client.SendMailAsync(mail, cancellationToken);
        logger.LogInformation("Contact lead sent by SMTP to configured recipient.");
    }
}
