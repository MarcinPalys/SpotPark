namespace SpotPark.Application.Interfaces;

public interface IEmailSender
{
    /// <summary>Sends an e-mail. Throws when the message cannot be sent.</summary>
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
}
