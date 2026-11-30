using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Sparrow.Api.Tests;

/// <summary>Login, logout and making sure inventory routes are locked without a login.</summary>
public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static Task<HttpResponseMessage> Login(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { username, password });

    [Fact]
    public async Task Inventory_routes_return_401_when_not_signed_in()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/items");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Please sign in", (await Json(response)).GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Health_check_works_without_signing_in()
    {
        var response = await factory.CreateClient().GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401()
    {
        var response = await Login(factory.CreateClient(), "staff", "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Wrong username or password",
            (await Json(response)).GetProperty("error").GetProperty("message").GetString());
    }

    [Fact]
    public async Task Missing_credentials_return_field_errors()
    {
        var response = await Login(factory.CreateClient(), "", "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var fields = (await Json(response)).GetProperty("error").GetProperty("fields");
        Assert.True(fields.TryGetProperty("username", out _));
        Assert.True(fields.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Sign_in_gives_access_and_sign_out_removes_it()
    {
        var client = factory.CreateClient();

        var login = await Login(client, "STAFF", "bike123"); // usernames are case-insensitive
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var me = await client.GetAsync("/api/auth/me");
        var meBody = await Json(me);
        Assert.Equal("staff", meBody.GetProperty("username").GetString());
        Assert.Equal("Staff", meBody.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/items")).StatusCode);

        var logout = await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/items")).StatusCode);
    }
}
