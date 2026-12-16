using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SpotPark.Application.Interfaces;
using SpotPark.BackgroundServices;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real API in memory against a real PostgreSQL server. Each test run gets its own throw-away
/// database (created with the EF migrations, dropped at the end), so the development database is untouched.
/// Server address (no password in the repository): environment variable SPOTPARK_TEST_POSTGRES, otherwise
/// ConnectionStrings:DefaultConnection from the API's user-secrets — only the database name is replaced.
/// </summary>
public class SpotParkApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _connectionString;

    public SpotParkApiFactory()
    {
        var server = Environment.GetEnvironmentVariable("SPOTPARK_TEST_POSTGRES")
            ?? new ConfigurationBuilder().AddUserSecrets(typeof(Program).Assembly, optional: true).Build()
                .GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(server))
            throw new InvalidOperationException(
                "No PostgreSQL server for integration tests. Set the API user-secret ConnectionStrings:DefaultConnection " +
                "or the SPOTPARK_TEST_POSTGRES environment variable.");

        _connectionString = new NpgsqlConnectionStringBuilder(server)
        {
            Database = $"spotpark_tests_{Guid.NewGuid():N}"[..40]
        }.ConnectionString;
    }

    /// <summary>Signing key used only by this test run.</summary>
    private static readonly string TestJwtKey = Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + Guid.NewGuid().ToString("N");

    public CapturingEmailSender Emails { get; } = new();
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("JwtSettings:SecretKey", TestJwtKey);
        builder.UseSetting("Payments:Provider", "Mock");
        builder.UseSetting("Payments:PublicApiUrl", "http://localhost");
        builder.UseSetting("Email:Provider", "Log");
        builder.UseSetting("Auth:RequireConfirmedEmail", "true");
        builder.UseSetting("Auth:PublicApiUrl", "http://localhost");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            // Expiry is triggered explicitly by the tests instead of the once-a-minute background job.
            var cleanup = services.Single(d => d.ImplementationType == typeof(UnpaidReservationCleanupService));
            services.Remove(cleanup);
        });
    }

    public async Task InitializeAsync()
    {
        // Create the schema before the host starts, so the startup role seeding runs against it.
        var options = new DbContextOptionsBuilder<SpotParkDbContext>().UseNpgsql(_connectionString).Options;
        await using var db = new SpotParkDbContext(options);
        await db.Database.MigrateAsync();

        _ = Services; // starts the host (runs IdentitySeeder)
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        var options = new DbContextOptionsBuilder<SpotParkDbContext>().UseNpgsql(_connectionString).Options;
        await using var db = new SpotParkDbContext(options);
        NpgsqlConnection.ClearAllPools();
        await db.Database.EnsureDeletedAsync();
    }

    public SpotParkDbContext CreateDbContext() =>
        Services.CreateScope().ServiceProvider.GetRequiredService<SpotParkDbContext>();

    public T GetService<T>() where T : notnull => Services.CreateScope().ServiceProvider.GetRequiredService<T>();
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<SpotParkApiFactory>
{
    public const string Name = "SpotPark API";
}
