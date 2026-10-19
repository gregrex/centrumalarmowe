namespace Alarm112.AdminWeb.Mail;

public interface IContactMailSender
{
    bool Enabled { get; }
    bool IsConfigured { get; }
    Task SendAsync(string name, string email, string? company, string message, CancellationToken cancellationToken);
}
