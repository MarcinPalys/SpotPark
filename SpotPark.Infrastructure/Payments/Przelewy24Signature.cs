using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace SpotPark.Infrastructure.Payments;

/// <summary>
/// Przelewy24 "sign" checksum: SHA-384 (lowercase hex) of a JSON object with fields in a fixed order,
/// equivalent to PHP json_encode(..., JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES).
/// </summary>
public static class Przelewy24Signature
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string ForRegister(string sessionId, int merchantId, int amount, string currency, string crc)
        => Hash(new { sessionId, merchantId, amount, currency, crc });

    public static string ForVerify(string sessionId, long orderId, int amount, string currency, string crc)
        => Hash(new { sessionId, orderId, amount, currency, crc });

    public static string ForNotification(int merchantId, int posId, string sessionId, int amount, int originAmount,
        string currency, long orderId, int methodId, string statement, string crc)
        => Hash(new { merchantId, posId, sessionId, amount, originAmount, currency, orderId, methodId, statement, crc });

    // Anonymous types keep property declaration order, which the checksum depends on.
    private static string Hash(object fields)
    {
        var json = JsonSerializer.Serialize(fields, JsonOptions);
        return Convert.ToHexStringLower(SHA384.HashData(Encoding.UTF8.GetBytes(json)));
    }

    public static bool Matches(string expected, string? actual)
        => actual != null && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(actual.ToLowerInvariant()));
}
