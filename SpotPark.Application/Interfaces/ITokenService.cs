namespace SpotPark.Application.Interfaces;

public interface ITokenService
{
    /// <summary>JWT with the user's id, e-mail, names and roles.</summary>
    string GenerateToken(UserInfo user);
}
