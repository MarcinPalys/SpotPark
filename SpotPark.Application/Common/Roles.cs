namespace SpotPark.Application.Common;

/// <summary>Account roles. Every account is a Driver (can book); an Owner can additionally list parking spots.</summary>
public static class Roles
{
    public const string Driver = "Driver";
    public const string Owner = "Owner";

    public static readonly string[] All = [Driver, Owner];
}

/// <summary>Account type chosen at registration.</summary>
public enum AccountType
{
    Driver,
    Owner
}
