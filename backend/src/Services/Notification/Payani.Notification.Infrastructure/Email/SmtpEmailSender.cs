using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Email;

/// <summary>E-mail settings (section "Email"). The SMTP user name and password come from user-secrets or environment variables.</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Smtp sends with the SMTP server below; Log writes e-mails to the log.</summary>
    public EmailProvider Provider { get; set; } = EmailProvider.Smtp;

    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    /// <summary>StartTls (port 587), SslOnConnect (port 465) or None (a local test server such as smtp4dev).</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "no-reply@payani.lk";

    public string FromName { get; set; } = "Payani";
}

public enum EmailProvider
{
    Smtp = 1,
    Log = 2,
}

/// <summary>Sends e-mail with MailKit: a plain text part and a simple HTML part made from the same text.</summary>
public sealed partial class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task<DeliveryResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(new MailboxAddress(message.ToName ?? string.Empty, message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = ToHtml(message.Subject, message.TextBody) }.ToMessageBody();

        try
        {
            using var smtp = new SmtpClient();
            await smtp.ConnectAsync(settings.Host, settings.Port, settings.Security, cancellationToken);
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                await smtp.AuthenticateAsync(settings.UserName, settings.Password ?? string.Empty, cancellationToken);
            }

            var answer = await smtp.SendAsync(mime, cancellationToken);
            await smtp.DisconnectAsync(quit: true, cancellationToken);
            if (answer.RejectedRecipients.Count > 0)
            {
                return DeliveryResult.Failed($"SMTP rejected {message.To}: {answer.ResponseText}");
            }

            return DeliveryResult.Sent(Shorten(string.IsNullOrWhiteSpace(answer.ResponseText) ? mime.MessageId ?? "sent" : answer.ResponseText, 100));
        }
        catch (Exception exception) when (exception is SmtpCommandException or SmtpProtocolException or AuthenticationException or ServiceNotConnectedException or SocketException or IOException or SslHandshakeException)
        {
            LogFailed(exception);
            return DeliveryResult.Failed($"SMTP: {exception.Message}");
        }
    }

    /// <summary>The text as HTML: escaped, one paragraph per blank-line block, links made clickable.</summary>
    internal static string ToHtml(string subject, string text)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>").Append(WebUtility.HtmlEncode(subject)).Append("</title></head>");
        html.Append("<body style=\"font-family:Arial,'Noto Sans Tamil','Noto Sans Sinhala',sans-serif;color:#1f2933;line-height:1.5;max-width:560px;margin:0 auto;padding:24px\">");
        html.Append("<p style=\"font-size:22px;font-weight:bold;color:#0f766e;margin:0 0 16px\">Payani</p>");
        foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var encoded = WebUtility.HtmlEncode(paragraph.Trim()).Replace("\n", "<br>", StringComparison.Ordinal);
            html.Append("<p>").Append(Link().Replace(encoded, match => $"<a href=\"{match.Value}\" style=\"color:#0f766e\">{match.Value}</a>")).Append("</p>");
        }

        html.Append("</body></html>");
        return html.ToString();
    }

    private static string Shorten(string text, int length) => text.Length > length ? text[..length] : text;

    [GeneratedRegex(@"https?://[^\s<]+")]
    private static partial Regex Link();

    [LoggerMessage(Level = LogLevel.Error, Message = "The SMTP server refused or could not be reached")]
    private partial void LogFailed(Exception exception);
}
