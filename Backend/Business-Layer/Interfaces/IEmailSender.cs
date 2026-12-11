namespace Business_Layer.Interfaces;

public interface IEmailSender
{
    Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken = default);

    Task SendAsync(string toAddress, string subject, string body, byte[] attachmentBytes, string attachmentFileName, string attachmentMimeType = "application/pdf", CancellationToken cancellationToken = default);

    Task SendBccAsync(
        IReadOnlyList<string> bccAddresses,
        string subject,
        string body,
        CancellationToken cancellationToken = default);
}
