using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SpotPark.Application.Common;
using SpotPark.Application.Interfaces;
using SpotPark.Infrastructure.Email;
using SpotPark.Infrastructure.Payments;
using SpotPark.Domain.Interfaces.Repositories;
using SpotPark.Infrastructure.Identity;
using SpotPark.Infrastructure.Persistence;
using SpotPark.Infrastructure.Repositories;
using SpotPark.Infrastructure.Services;

namespace SpotPark.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Database — the connection string (with password) is a secret: user-secrets locally, environment in production.
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not set. Run: dotnet user-secrets set " +
                "\"ConnectionStrings:DefaultConnection\" \"Host=localhost;Port=5432;Database=mydb;Username=...;Password=...\" --project SpotPark");
        services.AddDbContext<SpotParkDbContext>(options => options.UseNpgsql(connectionString));

        // Identity
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
            })
            .AddEntityFrameworkStores<SpotParkDbContext>()
            .AddErrorDescriber<PolishIdentityErrorDescriber>()
            .AddDefaultTokenProviders();

        // Confirmation links stay valid for 2 days.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(2));

        // E-mail
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        var emailProvider = configuration[$"{EmailOptions.SectionName}:Provider"] ?? "Log";
        if (emailProvider.Equals("Smtp", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(configuration[$"{EmailOptions.SectionName}:Smtp:Host"]))
                throw new InvalidOperationException("Email:Provider is Smtp but Email:Smtp:Host is missing");
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else if (emailProvider.Equals("Log", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, LogEmailSender>();
        }
        else
        {
            throw new InvalidOperationException($"Unknown e-mail provider '{emailProvider}' (use Log or Smtp)");
        }

        // JWT Authentication
        var jwtSecret = configuration["JwtSettings:SecretKey"];
        if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
            throw new InvalidOperationException(
                "JwtSettings:SecretKey is missing or shorter than 32 characters. Run: dotnet user-secrets set " +
                "\"JwtSettings:SecretKey\" \"<random 32+ characters>\" --project SpotPark");

        services.AddAuthentication(options =>
        {
            // AddIdentity makes its cookie the default; this API uses only JWT (incl. 403 for missing roles).
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                ValidateIssuer = false,
                ValidateAudience = false,
                ClockSkew = TimeSpan.Zero
            };
        });

        // Repositories
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IParkingSpotRepository, ParkingSpotRepository>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IParkingSpotAvailabilityRepository, ParkingSpotAvailabilityRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IParkingSpotLock, ParkingSpotLock>();

        // Payments
        services.Configure<PaymentOptions>(configuration.GetSection(PaymentOptions.SectionName));
        services.Configure<Przelewy24Options>(configuration.GetSection(Przelewy24Options.SectionName));

        var provider = configuration[$"{PaymentOptions.SectionName}:Provider"] ?? "Mock";
        if (provider.Equals("Przelewy24", StringComparison.OrdinalIgnoreCase))
        {
            var p24 = configuration.GetSection(Przelewy24Options.SectionName);
            if (string.IsNullOrWhiteSpace(p24["CrcKey"]) || string.IsNullOrWhiteSpace(p24["ApiKey"]) ||
                string.IsNullOrWhiteSpace(p24["NotifyUrl"]) ||
                p24["MerchantId"] is null or "0" || p24["PosId"] is null or "0")
                throw new InvalidOperationException(
                    "Przelewy24 is selected but MerchantId, PosId, ApiKey, CrcKey or NotifyUrl is missing");

            services.AddHttpClient<IPaymentGateway, Przelewy24Gateway>();
        }
        else if (provider.Equals("Mock", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<MockPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<MockPaymentGateway>());
        }
        else
        {
            throw new InvalidOperationException($"Unknown payment provider '{provider}' (use Mock or Przelewy24)");
        }

        // Services
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<ITokenService, TokenService>();

        return services;
    }
}
