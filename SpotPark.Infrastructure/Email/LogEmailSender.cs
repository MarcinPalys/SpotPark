using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SpotPark.Application.Interfaces;

namespace SpotPark.Infrastructure.Email;

/// <summary>Development sender: writes the message (with its links) to the server log instead of sending it.</summary>
public partial class LogEmailSender : IEmailSender
{
    private readonly ILogger<LogEmailSender> _logger;

    public LogEmailSender(ILogger<LogEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var links = HrefRegex().Matches(htmlBody).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[1].Value));
        _logger.LogInformation("[E-MAIL] To: {To} | Subject: {Subject} | Links: {Links}",
            to, subject, string.Join(" ", links));
        return Task.CompletedTask;
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex HrefRegex();
}
