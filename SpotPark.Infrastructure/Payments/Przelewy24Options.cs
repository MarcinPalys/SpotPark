namespace SpotPark.Infrastructure.Payments;

/// <summary>Configuration section "Przelewy24". Keep the keys out of git (user-secrets / environment variables).</summary>
public class Przelewy24Options
{
    public const string SectionName = "Przelewy24";

    public int MerchantId { get; set; }

    /// <summary>Shop id; by default the same as the merchant id. Also the Basic Auth user name.</summary>
    public int PosId { get; set; }

    /// <summary>"Reports key" (secretId) from the P24 panel — the Basic Auth password.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>CRC key from the P24 panel, used to compute the "sign" checksums.</summary>
    public string CrcKey { get; set; } = string.Empty;

    public bool Sandbox { get; set; } = true;

    /// <summary>Publicly reachable URL of POST /api/payments/webhook/przelewy24 (urlStatus).</summary>
    public string NotifyUrl { get; set; } = string.Empty;

    public string BaseUrl => Sandbox ? "https://sandbox.przelewy24.pl" : "https://secure.przelewy24.pl";
}
