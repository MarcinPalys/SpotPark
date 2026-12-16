using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SpotPark.Application.Interfaces;

namespace SpotPark.Infrastructure.Email;

public class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;

    public SmtpEmailSender(IOptions<EmailOptions> options)
    {
        _options = options.Value;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(to);

        using var client = new SmtpClient(_options.Smtp.Host, _options.Smtp.Port)
        {
            EnableSsl = _options.Smtp.EnableSsl
        };
        if (!string.IsNullOrEmpty(_options.Smtp.UserName))
            client.Credentials = new NetworkCredential(_options.Smtp.UserName, _options.Smtp.Password);

        await client.SendMailAsync(message, ct);
    }
}
