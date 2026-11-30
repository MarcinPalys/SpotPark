using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SpotPark.Application.Common;
using SpotPark.Application.Interfaces;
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
        // Database
        services.AddDbContext<SpotParkDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        // Identity
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<SpotParkDbContext>()
            .AddDefaultTokenProviders();

        // JWT Authentication
        var jwtSecret = configuration["JwtSettings:SecretKey"]
            ?? throw new InvalidOperationException("JWT secret key is not configured");

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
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
