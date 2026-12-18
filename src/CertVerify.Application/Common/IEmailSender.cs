namespace CertVerify.Application.Common;

public interface IEmailSender
{
    /// <summary>Sends one plain-text email.</summary>
    Task SendAsync(IReadOnlyCollection<string> to, string subject, string body, CancellationToken cancellationToken = default);
}
