using System.Buffers.Text;
using System.Text;
using Microsoft.AspNetCore.Identity;
using SpotPark.Application.Interfaces;
using SpotPark.Infrastructure.Identity;

namespace SpotPark.Infrastructure.Services;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public IdentityService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<CreateUserResult> CreateUserAsync(string email, string password, string firstName,
        string lastName, IEnumerable<string> roles)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName
        };

        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var duplicate = result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName");
            // The user name is the e-mail, so a taken address is reported twice with the same text — keep one.
            var errors = result.Errors.Select(e => e.Description).Distinct().ToList();
            return new CreateUserResult(false, string.Empty, duplicate, errors);
        }

        var roleResult = await _userManager.AddToRolesAsync(user, roles);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user); // do not leave an account without roles behind
            return new CreateUserResult(false, string.Empty, false,
                roleResult.Errors.Select(e => e.Description).ToList());
        }

        return new CreateUserResult(true, user.Id, false, []);
    }

    public async Task<UserInfo?> ValidateUserAsync(string email, string password)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null || !await _userManager.CheckPasswordAsync(user, password))
            return null;

        return await ToInfoAsync(user);
    }

    public async Task<UserInfo?> GetUserByIdAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user == null ? null : await ToInfoAsync(user);
    }

    public async Task<UserInfo?> GetUserByEmailAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var user = await _userManager.FindByEmailAsync(email);
        return user == null ? null : await ToInfoAsync(user);
    }

    public async Task<bool> UpdateUserAsync(string userId, string firstName, string lastName)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;
        user.FirstName = firstName;
        user.LastName = lastName;
        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded;
    }

    public async Task<bool> AddToRoleAsync(string userId, string role)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;
        if (await _userManager.IsInRoleAsync(user, role)) return true;
        return (await _userManager.AddToRoleAsync(user, role)).Succeeded;
    }

    public async Task<string?> GenerateEmailConfirmationTokenAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return null;

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
    }

    public async Task<bool> ConfirmEmailAsync(string userId, string token)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return false;
        if (user.EmailConfirmed) return true;

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(token));
        }
        catch (FormatException)
        {
            return false;
        }

        return (await _userManager.ConfirmEmailAsync(user, decoded)).Succeeded;
    }

    private async Task<UserInfo> ToInfoAsync(ApplicationUser user)
    {
        var roles = (await _userManager.GetRolesAsync(user)).OrderBy(r => r).ToList();
        return new UserInfo(user.Id, user.Email!, user.FirstName, user.LastName, user.ProfileImageUrl,
            user.CreatedAt, user.EmailConfirmed, roles);
    }
}
