using SpotPark.Application.Interfaces;

namespace SpotPark.UnitTests.TestDoubles;

/// <summary>Clock the test can move: all services read "now" from TimeProvider.</summary>
public class MutableTimeProvider(DateTime utcNow) : TimeProvider
{
    public DateTime UtcNow { get; set; } = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
    public override DateTimeOffset GetUtcNow() => new(UtcNow);
    public void Advance(TimeSpan by) => UtcNow += by;
}

/// <summary>Runs the work directly (no database) and records which spots were locked.</summary>
public class PassThroughSpotLock : IParkingSpotLock
{
    public List<int> LockedSpots { get; } = new();

    public Task<T> RunExclusiveAsync<T>(int parkingSpotId, Func<Task<T>> work)
    {
        LockedSpots.Add(parkingSpotId);
        return work();
    }
}

public class CapturingEmailSender : IEmailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = new();
    public bool Fail { get; set; }

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (Fail) throw new InvalidOperationException("SMTP down");
        Sent.Add((to, subject, htmlBody));
        return Task.CompletedTask;
    }
}

public class FakeTokenService : ITokenService
{
    public string GenerateToken(UserInfo user) => $"token-for:{user.Id}:{string.Join(",", user.Roles)}";
}

/// <summary>In-memory stand-in for ASP.NET Identity with the behaviour the services rely on.</summary>
public class FakeIdentityService : IIdentityService
{
    private class Account
    {
        public required string Id;
        public required string Email;
        public required string Password;
        public required string FirstName;
        public required string LastName;
        public bool EmailConfirmed;
        public List<string> Roles = new();
        public string? ConfirmationToken;
    }

    private readonly List<Account> _accounts = new();

    public IReadOnlyList<string> CreateErrors { get; set; } = [];

    public async Task<CreateUserResult> CreateUserAsync(string email, string password, string firstName, string lastName,
        IEnumerable<string> roles)
    {
        if (_accounts.Any(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            return new CreateUserResult(false, string.Empty, true, ["Konto z tym adresem e-mail już istnieje."]);
        if (CreateErrors.Count > 0)
            return new CreateUserResult(false, string.Empty, false, CreateErrors);

        var account = new Account
        {
            Id = Guid.NewGuid().ToString(), Email = email, Password = password,
            FirstName = firstName, LastName = lastName, Roles = roles.ToList()
        };
        _accounts.Add(account);
        return await Task.FromResult(new CreateUserResult(true, account.Id, false, []));
    }

    public Task<UserInfo?> ValidateUserAsync(string email, string password) =>
        Task.FromResult(_accounts.FirstOrDefault(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase) && a.Password == password) is { } a
            ? ToInfo(a) : null);

    public Task<UserInfo?> GetUserByIdAsync(string userId) =>
        Task.FromResult(_accounts.FirstOrDefault(a => a.Id == userId) is { } a ? ToInfo(a) : null);

    public Task<UserInfo?> GetUserByEmailAsync(string email) =>
        Task.FromResult(_accounts.FirstOrDefault(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase)) is { } a ? ToInfo(a) : null);

    public Task<bool> UpdateUserAsync(string userId, string firstName, string lastName) => Task.FromResult(false);

    public Task<bool> AddToRoleAsync(string userId, string role)
    {
        var account = _accounts.FirstOrDefault(a => a.Id == userId);
        if (account == null) return Task.FromResult(false);
        if (!account.Roles.Contains(role)) account.Roles.Add(role);
        return Task.FromResult(true);
    }

    public Task<string?> GenerateEmailConfirmationTokenAsync(string userId)
    {
        var account = _accounts.FirstOrDefault(a => a.Id == userId);
        if (account == null) return Task.FromResult<string?>(null);
        account.ConfirmationToken = Guid.NewGuid().ToString("N");
        return Task.FromResult<string?>(account.ConfirmationToken);
    }

    public Task<bool> ConfirmEmailAsync(string userId, string token)
    {
        var account = _accounts.FirstOrDefault(a => a.Id == userId);
        if (account == null || account.ConfirmationToken != token) return Task.FromResult(false);
        account.EmailConfirmed = true;
        return Task.FromResult(true);
    }

    /// <summary>Test helper: creates a ready-to-use account.</summary>
    public string Seed(string email, string password, bool emailConfirmed, params string[] roles)
    {
        var account = new Account
        {
            Id = Guid.NewGuid().ToString(), Email = email, Password = password,
            FirstName = "Jan", LastName = "Test", EmailConfirmed = emailConfirmed, Roles = roles.ToList()
        };
        _accounts.Add(account);
        return account.Id;
    }

    private static UserInfo ToInfo(Account a) =>
        new(a.Id, a.Email, a.FirstName, a.LastName, null, DateTime.UtcNow, a.EmailConfirmed, a.Roles.OrderBy(r => r).ToList());
}
