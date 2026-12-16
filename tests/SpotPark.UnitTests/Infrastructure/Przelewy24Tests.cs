using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SpotPark.Application.Interfaces;
using SpotPark.Infrastructure.Payments;

namespace SpotPark.UnitTests.Infrastructure;

public class Przelewy24SignatureTests
{
    // Reference checksums computed independently with Python:
    // hashlib.sha384(json.dumps(fields, separators=(',', ':'), ensure_ascii=False).encode()).hexdigest()
    // — equivalent to PHP json_encode(JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES) from the P24 docs.

    [Fact]
    public void RegisterSign_MatchesReference()
    {
        Assert.Equal(
            "1720ad689f5306f150fb7428482071f2c378f5855604ed83ebca2cee1332c502056070591a29a58107e34ec8fe08e851",
            Przelewy24Signature.ForRegister("unique-session-id", 999999, 1234, "PLN", "crc-from-p24-panel"));
    }

    [Fact]
    public void VerifySign_MatchesReference()
    {
        Assert.Equal(
            "0c46134fe62afb0eec859a751c7d062681074b47f34715d2b8863e409acda2e847c9f166163d0be15c76daaed21ffba9",
            Przelewy24Signature.ForVerify("unique-session-id", 999999, 1234, "PLN", "crc-from-p24-panel"));
    }

    [Fact]
    public void NotificationSign_WithPolishCharactersAndSlash_MatchesReference()
    {
        Assert.Equal(
            "94a9dd94d962d729770fda6e936cb6a1907989851f0c1f120447cfc21fe1ce2f1058c8e424089fb2b3109c12b8c93a25",
            Przelewy24Signature.ForNotification(11, 11, "SP-1-x", 4000, 4000, "PLN", 77, 25, "Płatność/SpotPark", "crc"));
    }
}

public class Przelewy24GatewayTests
{
    private readonly Przelewy24Options _options = new()
    {
        MerchantId = 11, PosId = 11, ApiKey = "key", CrcKey = "crc", Sandbox = true,
        NotifyUrl = "https://example.test/api/payments/webhook/przelewy24"
    };
    private readonly FakeP24Server _server = new();
    private readonly Przelewy24Gateway _gateway;

    public Przelewy24GatewayTests()
    {
        _gateway = new Przelewy24Gateway(new HttpClient(_server), Options.Create(_options), NullLogger<Przelewy24Gateway>.Instance);
    }

    private static readonly GatewayRegisterRequest Registration =
        new("SP-1-x", 4000, "PLN", "SpotPark - rezerwacja #1", "d@example.test", "http://localhost:5173/payments/return?paymentId=1", 15);

    private string Notification(string? sign = null, int merchantId = 11) => JsonSerializer.Serialize(new
    {
        merchantId, posId = 11, sessionId = "SP-1-x", amount = 4000, originAmount = 4000, currency = "PLN",
        orderId = 77L, methodId = 25, statement = "Płatność/SpotPark",
        sign = sign ?? Przelewy24Signature.ForNotification(11, 11, "SP-1-x", 4000, 4000, "PLN", 77, 25, "Płatność/SpotPark", "crc")
    });

    [Fact]
    public async Task Register_PostsSignedRequestWithBasicAuth_AndReturnsSandboxRedirect()
    {
        var registration = await _gateway.RegisterAsync(Registration);

        Assert.Equal("https://sandbox.przelewy24.pl/trnRequest/TOKEN123", registration.RedirectUrl);
        var request = Assert.Single(_server.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("https://sandbox.przelewy24.pl/api/v1/transaction/register", request.Url);
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("11:key")), request.Authorization);

        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(4000, body.RootElement.GetProperty("amount").GetInt32());
        Assert.Equal(15, body.RootElement.GetProperty("timeLimit").GetInt32());
        Assert.Equal(_options.NotifyUrl, body.RootElement.GetProperty("urlStatus").GetString());
        Assert.Equal(Przelewy24Signature.ForRegister("SP-1-x", 11, 4000, "PLN", "crc"), body.RootElement.GetProperty("sign").GetString());
    }

    [Fact]
    public async Task Register_WhenGatewayReturnsError_Throws()
    {
        _server.Fail = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => _gateway.RegisterAsync(Registration));
    }

    [Fact]
    public void ParseNotification_WithValidSign_ReturnsNotification()
    {
        Assert.Equal(new GatewayNotification("SP-1-x", 4000, "PLN", 77), _gateway.ParseNotification(Notification()));
    }

    [Fact]
    public void ParseNotification_SignIsCaseInsensitive()
    {
        var sign = Przelewy24Signature.ForNotification(11, 11, "SP-1-x", 4000, 4000, "PLN", 77, 25, "Płatność/SpotPark", "crc");
        Assert.NotNull(_gateway.ParseNotification(Notification(sign.ToUpperInvariant())));
    }

    [Fact]
    public void ParseNotification_RejectsForgedSignOtherMerchantAndGarbage()
    {
        Assert.Null(_gateway.ParseNotification(Notification(new string('0', 96))));
        Assert.Null(_gateway.ParseNotification(Notification(merchantId: 12)));
        Assert.Null(_gateway.ParseNotification("not json"));
    }

    [Fact]
    public async Task Verify_SendsSignedPut_AndReportsResult()
    {
        var notification = new GatewayNotification("SP-1-x", 4000, "PLN", 77);

        Assert.True(await _gateway.VerifyAsync(notification));
        var request = Assert.Single(_server.Requests);
        Assert.Equal("PUT", request.Method);
        Assert.EndsWith("/api/v1/transaction/verify", request.Url);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(77, body.RootElement.GetProperty("orderId").GetInt64());
        Assert.Equal(Przelewy24Signature.ForVerify("SP-1-x", 77, 4000, "PLN", "crc"), body.RootElement.GetProperty("sign").GetString());

        _server.Fail = true;
        Assert.False(await _gateway.VerifyAsync(notification));
    }

    private sealed class FakeP24Server : HttpMessageHandler
    {
        public record Request(string Method, string Url, string? Authorization, string Body);
        public List<Request> Requests { get; } = new();
        public bool Fail { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
            Requests.Add(new Request(request.Method.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), body));

            if (Fail)
                return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"error\":\"x\",\"code\":400}") };

            var json = request.RequestUri.AbsolutePath.EndsWith("register")
                ? "{\"data\":{\"token\":\"TOKEN123\"},\"responseCode\":0}"
                : "{\"data\":{\"status\":\"success\"},\"responseCode\":0}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }
}
