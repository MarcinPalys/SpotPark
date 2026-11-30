using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SpotPark.Application.Common;
using SpotPark.Application.Interfaces;
using SpotPark.Domain.Enums;

namespace SpotPark.Infrastructure.Payments;

/// <summary>
/// Development stand-in for Przelewy24. Instead of a bank page the payer is sent to
/// GET /api/payments/mock/checkout/{sessionId}, which simulates the gateway: on success it produces
/// a signed notification that goes through the same handling as a real one. No real money is involved.
/// </summary>
public class MockPaymentGateway : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, GatewayRegisterRequest> _sessions = new();
    private readonly byte[] _secret = RandomNumberGenerator.GetBytes(32); // notifications only valid for this process
    private readonly PaymentOptions _options;
    private long _nextOrderId = 1;

    public MockPaymentGateway(IOptions<PaymentOptions> options)
    {
        _options = options.Value;
    }

    public PaymentMethod Method => PaymentMethod.Mock;

    public Task<GatewayRegistration> RegisterAsync(GatewayRegisterRequest request, CancellationToken ct = default)
    {
        _sessions[request.SessionId] = request;
        var url = $"{_options.PublicApiUrl.TrimEnd('/')}/api/payments/mock/checkout/{Uri.EscapeDataString(request.SessionId)}";
        return Task.FromResult(new GatewayRegistration(url));
    }

    /// <summary>Simulates the payer completing the payment; returns the notification body and where to send the payer back.</summary>
    public (string NotificationBody, string ReturnUrl)? SimulatePayment(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session)) return null;

        var orderId = Interlocked.Increment(ref _nextOrderId);
        var payload = new MockNotification(session.SessionId, session.AmountMinor, session.Currency, orderId, null);
        var body = JsonSerializer.Serialize(payload with { Sign = Sign(payload) });
        return (body, session.ReturnUrl);
    }

    public string? GetReturnUrl(string sessionId)
        => _sessions.TryGetValue(sessionId, out var session) ? session.ReturnUrl : null;

    public GatewayNotification? ParseNotification(string body)
    {
        MockNotification? n;
        try
        {
            n = JsonSerializer.Deserialize<MockNotification>(body);
        }
        catch (JsonException)
        {
            return null;
        }

        if (n?.Sign == null || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(Sign(n)), Encoding.ASCII.GetBytes(n.Sign)))
            return null;

        return new GatewayNotification(n.SessionId, n.Amount, n.Currency, n.OrderId);
    }

    public Task<bool> VerifyAsync(GatewayNotification notification, CancellationToken ct = default)
        => Task.FromResult(_sessions.TryRemove(notification.SessionId, out _));

    private string Sign(MockNotification n)
        => Convert.ToHexStringLower(HMACSHA256.HashData(_secret,
            Encoding.UTF8.GetBytes($"{n.SessionId}|{n.Amount}|{n.Currency}|{n.OrderId}")));

    private sealed record MockNotification(string SessionId, int Amount, string Currency, long OrderId, string? Sign);
}
