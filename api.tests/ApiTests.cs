using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Sparrow.Api.Tests;

/// <summary>Starts the real app in memory against a temporary, empty SQLite file.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"sparrow-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Database:Path", _dbPath);
        builder.UseSetting("Database:Seed", "false");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools(); // release the file so it can be deleted
        try { File.Delete(_dbPath); } catch (IOException) { }
    }
}

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    // Sign in with the default staff account before each test; the client keeps the cookie.
    public async Task InitializeAsync()
    {
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = "staff", password = "bike123" });
        login.EnsureSuccessStatusCode();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static object ValidItem(string sku) => new
    {
        sku,
        name = "11-speed chain",
        category = "Parts",
        location = "B2",
        priceCents = 4499,
        quantity = 3,
        reorderLevel = 2,
    };

    private async Task<int> CreateItem(string sku)
    {
        var response = await _client.PostAsJsonAsync("/api/items", ValidItem(sku));
        response.EnsureSuccessStatusCode();
        return (await Json(response)).GetProperty("id").GetInt32();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Post_item_creates_it()
    {
        var response = await _client.PostAsJsonAsync("/api/items", ValidItem("CHN-A"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("CHN-A", body.GetProperty("sku").GetString());
        Assert.Equal(3, body.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Post_item_returns_field_errors_for_bad_input()
    {
        var response = await _client.PostAsJsonAsync("/api/items",
            new { sku = "bad sku!", name = "", category = "Snacks", priceCents = -1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = (await Json(response)).GetProperty("error").GetProperty("fields");
        var names = fields.EnumerateObject().Select(f => f.Name).Order().ToArray();
        Assert.Equal(new[] { "category", "name", "priceCents", "reorderLevel", "sku" }, names);
    }

    [Fact]
    public async Task Post_item_with_duplicate_sku_returns_409()
    {
        await CreateItem("CHN-DUP");

        var response = await _client.PostAsJsonAsync("/api/items", ValidItem("chn-dup"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_json_returns_400_with_error_message()
    {
        var response = await _client.PostAsync("/api/items",
            new StringContent("{not json", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Request body must be valid JSON",
            (await Json(response)).GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Put_item_updates_details_but_not_quantity()
    {
        var id = await CreateItem("CHN-PUT");

        var response = await _client.PutAsJsonAsync($"/api/items/{id}", new
        {
            sku = "CHN-PUT", name = "Chain 11sp", category = "Parts", location = "B2",
            priceCents = 4499, reorderLevel = 2, quantity = 999,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Chain 11sp", body.GetProperty("name").GetString());
        Assert.Equal(3, body.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Selling_more_than_in_stock_returns_409()
    {
        var id = await CreateItem("CHN-OVER");

        var response = await _client.PostAsJsonAsync($"/api/items/{id}/movements", new { type = "SELL", quantity = 4 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Only 3", (await Json(response)).GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Stock_count_adjustment_requires_a_note()
    {
        var id = await CreateItem("CHN-ADJ");

        var response = await _client.PostAsJsonAsync($"/api/items/{id}/movements", new { type = "ADJUST", quantity = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await Json(response)).GetProperty("error").GetProperty("fields").TryGetProperty("note", out _));
    }

    [Fact]
    public async Task Sale_updates_stock_and_low_item_appears_in_reorder_list()
    {
        var id = await CreateItem("CHN-LOW");

        var sale = await _client.PostAsJsonAsync($"/api/items/{id}/movements", new { type = "SELL", quantity = 2, note = "Walk-in" });
        Assert.Equal(HttpStatusCode.Created, sale.StatusCode);
        var saleBody = await Json(sale);
        Assert.Equal(1, saleBody.GetProperty("quantity").GetInt32());
        Assert.Equal("staff", saleBody.GetProperty("movements")[0].GetProperty("createdBy").GetString());

        var reorder = await Json(await _client.GetAsync("/api/reorder"));
        var entry = reorder.EnumerateArray().Single(i => i.GetProperty("sku").GetString() == "CHN-LOW");
        Assert.Equal(3, entry.GetProperty("suggestedOrder").GetInt32());
    }

    [Theory]
    [InlineData("/api/items/12345")]
    [InlineData("/api/items/abc")]
    [InlineData("/api/nope")]
    public async Task Unknown_items_and_routes_return_json_404(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await Json(response)).TryGetProperty("error", out _));
    }
}
