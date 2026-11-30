namespace SpotPark.Application.Common;

/// <summary>Configuration section "Payments".</summary>
public class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>"Mock" (local development, no real money) or "Przelewy24".</summary>
    public string Provider { get; set; } = "Mock";

    /// <summary>Frontend page the payer returns to; "?paymentId={id}" is appended.</summary>
    public string ReturnUrl { get; set; } = "http://localhost:5173/payments/return";

    /// <summary>Public address of this API (used by the mock gateway's checkout link).</summary>
    public string PublicApiUrl { get; set; } = "http://localhost:5233";

    /// <summary>How long a new reservation holds the spot while waiting for payment.</summary>
    public int PaymentDeadlineMinutes { get; set; } = 15;

    public string Currency { get; set; } = "PLN";
}
