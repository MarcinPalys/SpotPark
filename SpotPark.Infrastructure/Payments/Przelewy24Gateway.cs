using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Enums;

namespace SpotPark.Infrastructure.Payments;

/// <summary>
/// Przelewy24 REST API v1: transaction/register → payer redirect → notification on urlStatus → transaction/verify.
/// A transaction counts as paid only after a successful verify call.
/// </summary>
public class Przelewy24Gateway : IPaymentGateway
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly Przelewy24Options _options;
    private readonly ILogger<Przelewy24Gateway> _logger;

    public Przelewy24Gateway(HttpClient http, IOptions<Przelewy24Options> options, ILogger<Przelewy24Gateway> logger)
    {
        _options = options.Value;
        _logger = logger;
        _http = http;
        _http.BaseAddress = new Uri(_options.BaseUrl);
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.PosId}:{_options.ApiKey}"));
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }

    public PaymentMethod Method => PaymentMethod.Przelewy24;

    public async Task<GatewayRegistration> RegisterAsync(GatewayRegisterRequest request, CancellationToken ct = default)
    {
        var body = new
        {
            merchantId = _options.MerchantId,
            posId = _options.PosId,
            sessionId = request.SessionId,
            amount = request.AmountMinor,
            currency = request.Currency,
            description = request.Description,
            email = request.Email,
            country = "PL",
            language = "pl",
            urlReturn = request.ReturnUrl,
            urlStatus = _options.NotifyUrl,
            timeLimit = request.TimeLimitMinutes,
            sign = Przelewy24Signature.ForRegister(
                request.SessionId, _options.MerchantId, request.AmountMinor, request.Currency, _options.CrcKey)
        };

        using var response = await _http.PostAsJsonAsync("/api/v1/transaction/register", body, ct);
        var content = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Przelewy24 register failed ({Status}): {Body}", (int)response.StatusCode, content);
            throw new HttpRequestException($"Przelewy24 register failed with status {(int)response.StatusCode}");
        }

        var token = JsonDocument.Parse(content).RootElement.GetProperty("data").GetProperty("token").GetString()
            ?? throw new HttpRequestException("Przelewy24 register returned no token");

        return new GatewayRegistration($"{_options.BaseUrl}/trnRequest/{token}");
    }

    public GatewayNotification? ParseNotification(string body)
    {
        Przelewy24Notification? n;
        try
        {
            n = JsonSerializer.Deserialize<Przelewy24Notification>(body, WebJson);
        }
        catch (JsonException)
        {
            return null;
        }

        if (n == null || n.MerchantId != _options.MerchantId || n.PosId != _options.PosId)
            return null;

        var expected = Przelewy24Signature.ForNotification(n.MerchantId, n.PosId, n.SessionId, n.Amount,
            n.OriginAmount, n.Currency, n.OrderId, n.MethodId, n.Statement, _options.CrcKey);

        if (!Przelewy24Signature.Matches(expected, n.Sign))
        {
            _logger.LogWarning("Rejected Przelewy24 notification with invalid sign for session {SessionId}", n.SessionId);
            return null;
        }

        return new GatewayNotification(n.SessionId, n.Amount, n.Currency, n.OrderId);
    }

    public async Task<bool> VerifyAsync(GatewayNotification notification, CancellationToken ct = default)
    {
        var body = new
        {
            merchantId = _options.MerchantId,
            posId = _options.PosId,
            sessionId = notification.SessionId,
            amount = notification.AmountMinor,
            currency = notification.Currency,
            orderId = notification.OrderId,
            sign = Przelewy24Signature.ForVerify(notification.SessionId, notification.OrderId,
                notification.AmountMinor, notification.Currency, _options.CrcKey)
        };

        using var response = await _http.PutAsJsonAsync("/api/v1/transaction/verify", body, ct);
        var content = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Przelewy24 verify failed ({Status}): {Body}", (int)response.StatusCode, content);
            return false;
        }

        var status = JsonDocument.Parse(content).RootElement.GetProperty("data").GetProperty("status").GetString();
        return status == "success";
    }

    private sealed class Przelewy24Notification
    {
        public int MerchantId { get; set; }
        public int PosId { get; set; }
        public string SessionId { get; set; } = string.Empty;
        public int Amount { get; set; }
        public int OriginAmount { get; set; }
        public string Currency { get; set; } = "PLN";
        public long OrderId { get; set; }
        public int MethodId { get; set; }
        public string Statement { get; set; } = string.Empty;
        public string? Sign { get; set; }
    }
}
