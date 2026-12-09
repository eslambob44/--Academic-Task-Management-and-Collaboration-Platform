namespace Business_Layer.Interfaces;

public interface IEmailSender
{
    Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken = default);

    Task SendBccAsync(
        IReadOnlyList<string> bccAddresses,
        string subject,
        string body,
        CancellationToken cancellationToken = default);

    Task SendWithAttachmentAsync(
        string toAddress,
        string subject,
        string body,
        string attachmentFileName,
        byte[] attachmentContent,
        CancellationToken cancellationToken = default);
}
