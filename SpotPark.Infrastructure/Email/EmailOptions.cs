namespace SpotPark.Infrastructure.Email;

/// <summary>Configuration section "Email".</summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>"Log" (development: the message is written to the server log) or "Smtp".</summary>
    public string Provider { get; set; } = "Log";

    public string FromAddress { get; set; } = "no-reply@spotpark.local";
    public string FromName { get; set; } = "SpotPark";

    public SmtpSettings Smtp { get; set; } = new();

    public class SmtpSettings
    {
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool EnableSsl { get; set; } = true;
    }
}
