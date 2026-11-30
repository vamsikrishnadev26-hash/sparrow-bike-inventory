using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Sparrow.Api.Tests;

/// <summary>Owner-only staff management, and locking out people who leave.</summary>
public class UserTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<HttpClient> SignedIn(string username, string password)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return client;
    }

    private static async Task<int> CreateUser(HttpClient owner, string username, string password = "secret1")
    {
        var response = await owner.PostAsJsonAsync("/api/users", new { username, password, role = "Staff" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task Staff_cannot_manage_accounts()
    {
        var staff = await SignedIn("staff", "bike123");

        var response = await staff.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Owner_can_add_a_person_who_can_then_sign_in()
    {
        var owner = await SignedIn("owner", "owner123");
        await CreateUser(owner, "ravi");

        await SignedIn("ravi", "secret1");

        var list = await Json(await owner.GetAsync("/api/users"));
        Assert.Contains(list.EnumerateArray(), u => u.GetProperty("username").GetString() == "ravi");
    }

    [Fact]
    public async Task New_user_input_is_validated_and_usernames_are_unique()
    {
        var owner = await SignedIn("owner", "owner123");

        var bad = await owner.PostAsJsonAsync("/api/users", new { username = "x", password = "123", role = "Boss" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var fields = (await Json(bad)).GetProperty("error").GetProperty("fields");
        Assert.True(fields.TryGetProperty("username", out _));
        Assert.True(fields.TryGetProperty("password", out _));
        Assert.True(fields.TryGetProperty("role", out _));

        var duplicate = await owner.PostAsJsonAsync("/api/users", new { username = "STAFF", password = "secret1", role = "Staff" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Deactivating_someone_ends_their_open_session_and_blocks_sign_in()
    {
        var owner = await SignedIn("owner", "owner123");
        var id = await CreateUser(owner, "priya");
        var priya = await SignedIn("priya", "secret1");
        Assert.Equal(HttpStatusCode.OK, (await priya.GetAsync("/api/items")).StatusCode);

        var deactivate = await owner.PostAsync($"/api/users/{id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        // Her existing session stops working straight away...
        Assert.Equal(HttpStatusCode.Unauthorized, (await priya.GetAsync("/api/items")).StatusCode);
        // ...and she can't sign in again.
        var again = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "priya", password = "secret1" });
        Assert.Equal(HttpStatusCode.Unauthorized, again.StatusCode);
    }

    [Fact]
    public async Task Owner_cannot_deactivate_themselves()
    {
        var owner = await SignedIn("owner", "owner123");
        var list = await Json(await owner.GetAsync("/api/users"));
        var ownerId = list.EnumerateArray().Single(u => u.GetProperty("username").GetString() == "owner").GetProperty("id").GetInt32();

        var response = await owner.PostAsync($"/api/users/{ownerId}/deactivate", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Password_reset_replaces_the_old_password_and_signs_them_out()
    {
        var owner = await SignedIn("owner", "owner123");
        var id = await CreateUser(owner, "sam", "oldpass1");
        var sam = await SignedIn("sam", "oldpass1");

        var reset = await owner.PostAsJsonAsync($"/api/users/{id}/password", new { password = "newpass1" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await sam.GetAsync("/api/items")).StatusCode);
        var oldLogin = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "sam", password = "oldpass1" });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        await SignedIn("sam", "newpass1");
    }
}
