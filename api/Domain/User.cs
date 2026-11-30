namespace Sparrow.Api.Domain;

public static class Roles
{
    public const string Owner = "Owner"; // can manage staff accounts
    public const string Staff = "Staff"; // inventory only

    public static readonly string[] All = [Owner, Staff];
}

/// <summary>One person who can sign in. Passwords are stored only as a hash.</summary>
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Staff;

    /// <summary>Deactivated users can't sign in, and any session they still have stops working.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Stored in the sign-in cookie. Bumped when the user is deactivated or their password is reset,
    /// so every cookie issued before that is rejected on the next request.
    /// </summary>
    public int SessionVersion { get; set; }
}
