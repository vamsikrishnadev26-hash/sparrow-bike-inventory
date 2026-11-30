using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Sparrow.Api.Contracts;
using Sparrow.Api.Data;
using Sparrow.Api.Domain;
using Sparrow.Api.Endpoints;
using Sparrow.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// The repo root is one level above this project (api/). The database lives in data/,
// and the built React app in web/dist.
var repoRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, ".."));

string DatabasePath(IConfiguration config) =>
    config["Database:Path"] ?? Path.Combine(repoRoot, "data", "inventory.db");

builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://localhost:3000");

// Resolved lazily so tests can point Database:Path at a temporary file.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlite($"Data Source={DatabasePath(services.GetRequiredService<IConfiguration>())}"));
builder.Services.AddScoped<InventoryService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Cookie login. For API calls we return 401/403 as JSON instead of redirecting to a login page.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "sparrow.auth";
        options.Cookie.HttpOnly = true; // JavaScript can't read it
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromHours(8); // about one shift
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
            WriteJsonError(context.Response, StatusCodes.Status401Unauthorized, "Please sign in");
        options.Events.OnRedirectToAccessDenied = context =>
            WriteJsonError(context.Response, StatusCodes.Status403Forbidden, "Only the owner can do that");

        // On every request, check the account is still active and the session hasn't been revoked
        // (deactivation or password reset bumps SessionVersion). This is what locks out someone who left.
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var id = int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed) ? parsed : 0;
            var version = context.Principal?.FindFirstValue(AuthEndpoints.SessionVersionClaim);

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
            if (user is null || !user.IsActive || user.SessionVersion.ToString() != version)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy(UserEndpoints.OwnerOnly, policy => policy.RequireRole(Roles.Owner)));

builder.Services.Configure<JsonOptions>(options =>
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

// Throw on malformed JSON or bad query values so the error middleware below can
// return them in the same { error: { message } } shape as every other error.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

var app = builder.Build();

// Create the database on first run, add the demo accounts, and add sample stock.
await using (var scope = app.Services.CreateAsyncScope())
{
    Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath(app.Configuration))!);
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();

    // Demo accounts for a brand-new database. Change these passwords before real use.
    await SeedData.EnsureDefaultUsersAsync(
        db,
        scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(),
        [("owner", "owner123", Roles.Owner), ("staff", "bike123", Roles.Staff)]);

    if (app.Configuration.GetValue("Database:Seed", true) && !await db.Items.AnyAsync())
    {
        await SeedData.ApplyAsync(scope.ServiceProvider.GetRequiredService<InventoryService>());
        app.Logger.LogInformation("Seeded the database with sample stock.");
    }
}

// Maps exceptions to consistent JSON errors.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex) when (!context.Response.HasStarted)
    {
        var (status, message) = ex switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, ex.Message),
            ConflictException => (StatusCodes.Status409Conflict, ex.Message),
            BadHttpRequestException bad when context.Request.HasJsonContentType() =>
                (bad.StatusCode, "Request body must be valid JSON"),
            BadHttpRequestException bad => (bad.StatusCode, "Invalid request"),
            _ => (StatusCodes.Status500InternalServerError, "Something went wrong"),
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            app.Logger.LogError(ex, "Unhandled error for {Method} {Path}", context.Request.Method, context.Request.Path);
        }

        context.Response.Clear();
        await WriteJsonError(context.Response, status, message);
    }
});

// In production one process serves both the API and the built React app (no CORS needed).
var webDist = Path.Combine(repoRoot, "web", "dist");
var hasWebBuild = Directory.Exists(webDist);
if (hasWebBuild)
{
    var files = new PhysicalFileProvider(webDist);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthApi();
app.MapUserApi();
app.MapInventoryApi();

if (hasWebBuild)
{
    // Client-side routes fall back to the React app.
    app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = new PhysicalFileProvider(webDist) });
}

app.Run();

static Task WriteJsonError(HttpResponse response, int status, string message)
{
    response.StatusCode = status;
    return response.WriteAsJsonAsync(new ErrorEnvelope(new ApiError(message)));
}

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program { }
