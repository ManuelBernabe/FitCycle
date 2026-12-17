namespace FitCycle.Infrastructure.Services;

public interface IEmailService
{
    Task SendWelcomeEmailAsync(string toEmail, string username);
    Task SendActivationEmailAsync(string toEmail, string username, string activationUrl);
    Task SendDeployNotificationAsync(string status, string? environment = null);

    /// <summary>True when any transport (Brevo, Resend or SMTP) is configured.</summary>
    bool IsConfigured { get; }

    /// <summary>Sends an admin email with an optional file attached (off-site DB backups).</summary>
    Task SendWithAttachmentAsync(string toEmail, string subject, string html, EmailAttachment? attachment);
}

public record EmailAttachment(string FileName, byte[] Content, string ContentType = "application/octet-stream");
