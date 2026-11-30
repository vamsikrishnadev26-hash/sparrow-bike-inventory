using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Contracts;
using Sparrow.Api.Data;
using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Endpoints;

/// <summary>
/// Staff account management. Only the owner can use these.
/// When someone leaves, the owner deactivates them: they can't sign in again,
/// and any session they still have open stops working on the next request.
/// </summary>
public static class UserEndpoints
{
    public const string OwnerOnly = "OwnerOnly";

    public static void MapUserApi(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/users").RequireAuthorization(OwnerOnly);

        users.MapGet("/", async (AppDbContext db) =>
            (await db.Users.AsNoTracking().OrderBy(u => u.Username).ToListAsync())
                .Select(StaffUserResponse.From));

        users.MapPost("/", async Task<IResult> (NewUserRequest? body, AppDbContext db, IPasswordHasher<User> hasher) =>
        {
            var errors = Validation.ValidateNewUser(body);
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var username = body!.Username!.Trim();
            if (await db.Users.AnyAsync(u => u.Username == username))
            {
                throw new ConflictException($"Username {username} is already taken");
            }

            var user = new User { Username = username, Role = body.Role! };
            user.PasswordHash = hasher.HashPassword(user, body.Password!);
            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Created($"/api/users/{user.Id}", StaffUserResponse.From(user));
        });

        users.MapPost("/{id:int}/deactivate", async (int id, AppDbContext db, ClaimsPrincipal me) =>
        {
            var user = await FindAsync(db, id);
            if (user.Username.Equals(me.Identity?.Name, StringComparison.OrdinalIgnoreCase))
            {
                throw new ConflictException("You can't deactivate your own account");
            }

            user.IsActive = false;
            user.SessionVersion++; // signs them out everywhere
            await db.SaveChangesAsync();
            return StaffUserResponse.From(user);
        });

        users.MapPost("/{id:int}/activate", async (int id, AppDbContext db) =>
        {
            var user = await FindAsync(db, id);
            user.IsActive = true;
            await db.SaveChangesAsync();
            return StaffUserResponse.From(user);
        });

        users.MapPost("/{id:int}/password", async Task<IResult> (
            int id, PasswordRequest? body, AppDbContext db, IPasswordHasher<User> hasher) =>
        {
            var errors = new Dictionary<string, string>();
            Validation.ValidatePassword(body?.Password, errors);
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var user = await FindAsync(db, id);
            user.PasswordHash = hasher.HashPassword(user, body!.Password!);
            user.SessionVersion++; // old sessions must sign in again with the new password
            await db.SaveChangesAsync();
            return Results.Ok(StaffUserResponse.From(user));
        });
    }

    private static async Task<User> FindAsync(AppDbContext db, int id) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == id)
        ?? throw new NotFoundException($"User {id} not found");
}
