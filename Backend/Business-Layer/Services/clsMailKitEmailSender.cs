using Business_Layer.Interfaces;
using Business_Layer.Options;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Business_Layer.Services;

public class clsMailKitEmailSender : IEmailSender
{
    private readonly clsEmailSettings _settings;

    public clsMailKitEmailSender(IOptions<clsEmailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken = default)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(toAddress));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = body }.ToMessageBody();

        using var client = new SmtpClient();

        await client.ConnectAsync(_settings.Host, _settings.Port, ResolveSecurity(), cancellationToken);
        await client.AuthenticateAsync(_settings.UserName, _settings.Password, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    public async Task SendAsync(string toAddress, string subject, string body, byte[] attachmentBytes, string attachmentFileName, string attachmentMimeType = "application/pdf", CancellationToken cancellationToken = default)
    {
        if (attachmentBytes is null || attachmentBytes.Length == 0)
        {
            await SendAsync(toAddress, subject, body, cancellationToken);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(toAddress));
        message.Subject = subject;

        var bodyBuilder = new BodyBuilder { HtmlBody = body };
        bodyBuilder.Attachments.Add(attachmentFileName, attachmentBytes, ContentType.Parse(attachmentMimeType));
        message.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient();

        await client.ConnectAsync(_settings.Host, _settings.Port, ResolveSecurity(), cancellationToken);
        await client.AuthenticateAsync(_settings.UserName, _settings.Password, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    public async Task SendBccAsync(
        IReadOnlyList<string> bccAddresses,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        if (bccAddresses is null || bccAddresses.Count == 0)
        {
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        message.To.Add(MailboxAddress.Parse(_settings.FromAddress));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = body }.ToMessageBody();

        foreach (var address in bccAddresses)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                continue;
            }

            message.Bcc.Add(MailboxAddress.Parse(address.Trim()));
        }

        if (message.Bcc.Count == 0)
        {
            return;
        }

        using var client = new SmtpClient();

        await client.ConnectAsync(_settings.Host, _settings.Port, ResolveSecurity(), cancellationToken);
        await client.AuthenticateAsync(_settings.UserName, _settings.Password, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    private SecureSocketOptions ResolveSecurity() =>
        _settings.Security switch
        {
            "SslOnConnect" => SecureSocketOptions.SslOnConnect,
            "None" => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTlsWhenAvailable
        };
}
