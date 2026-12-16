using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SpotPark.Application.Common;
using SpotPark.Infrastructure.Persistence;

namespace SpotPark.Infrastructure.Identity;

/// <summary>
/// Startup seeding (idempotent): creates the roles and upgrades accounts created before roles existed —
/// they get Driver (plus Owner when they already list a spot) and are treated as e-mail-confirmed.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<SpotParkDbContext>();

        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var legacyUsers = await db.Users
            .Where(u => !db.UserRoles.Any(ur => ur.UserId == u.Id))
            .ToListAsync();

        foreach (var user in legacyUsers)
        {
            var ownsSpot = await db.ParkingSpots.AnyAsync(p => p.OwnerId == user.Id);
            await userManager.AddToRolesAsync(user, ownsSpot ? [Roles.Driver, Roles.Owner] : [Roles.Driver]);

            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await userManager.UpdateAsync(user);
            }
        }
    }
}
