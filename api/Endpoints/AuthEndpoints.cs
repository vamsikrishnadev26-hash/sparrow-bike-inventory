using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Contracts;
using Sparrow.Api.Data;
using Sparrow.Api.Domain;

namespace Sparrow.Api.Endpoints;

/// <summary>
/// Login, logout and "who am I". Signing in sets an HttpOnly cookie;
/// the browser sends it automatically with every later API call.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>Claim holding User.SessionVersion, checked on every request (see Program.cs).</summary>
    public const string SessionVersionClaim = "session_version";

    public static void MapAuthApi(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/login", async Task<IResult> (
            LoginRequest? body, AppDbContext db, IPasswordHasher<User> hasher, HttpContext http) =>
        {
            var username = body?.Username?.Trim() ?? "";
            var password = body?.Password ?? "";

            var errors = new Dictionary<string, string>();
            if (username.Length == 0) errors["username"] = "username is required";
            if (password.Length == 0) errors["password"] = "password is required";
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
            var passwordOk = user is not null &&
                hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

            // Same message for unknown user, wrong password and deactivated account,
            // so nobody can find out which usernames exist.
            if (user is null || !passwordOk || !user.IsActive)
            {
                return ApiErrors.Unauthorized("Wrong username or password");
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(SessionVersionClaim, user.SessionVersion.ToString()),
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

            return Results.Ok(new UserResponse(user.Username, user.Role));
        });

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        // The frontend calls this on load to find out if the user is already signed in.
        auth.MapGet("/me", (ClaimsPrincipal user) =>
                new UserResponse(user.Identity?.Name ?? "", user.FindFirstValue(ClaimTypes.Role) ?? Roles.Staff))
            .RequireAuthorization();
    }
}
