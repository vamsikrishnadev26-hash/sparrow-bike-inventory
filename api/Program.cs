using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Sparrow.Api.Contracts;
using Sparrow.Api.Data;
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

builder.Services.Configure<JsonOptions>(options =>
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);

// Throw on malformed JSON or bad query values so the error middleware below can
// return them in the same { error: { message } } shape as every other error.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

var app = builder.Build();

// Create the database on first run and fill it with sample stock.
await using (var scope = app.Services.CreateAsyncScope())
{
    Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath(app.Configuration))!);
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureCreatedAsync();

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
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ErrorEnvelope(new ApiError(message)));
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

app.MapInventoryApi();

if (hasWebBuild)
{
    // Client-side routes fall back to the React app.
    app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = new PhysicalFileProvider(webDist) });
}

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program { }
