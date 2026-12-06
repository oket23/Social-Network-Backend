using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialNetwork.Application.Auth.Responses;
using SocialNetwork.Application.Users.Responses;
using SocialNetwork.Infrastructure.Persistence;
using SocialNetwork.Tests.Infrastructure;

namespace SocialNetwork.Tests.Integration;

[Collection(ApiCollection.Name)]
public class PublicProfileTests
{
    private readonly ApiFactory _factory;

    public PublicProfileTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Search_ByPrefix_IgnoresCase_AndSkipsOthers()
    {
        var prefix = NewPrefix();
        var (client, _) = await CreateUser($"{prefix}_two");
        await CreateUser($"{prefix}_one");
        await CreateUser($"x{prefix}");

        var users = await Search(client, prefix.ToUpperInvariant());

        Assert.Equal([$"{prefix}_one", $"{prefix}_two"], users.Select(u => u.Username));
    }

    [Fact]
    public async Task Search_ExactMatch_IsFirst()
    {
        var prefix = NewPrefix();
        var (client, _) = await CreateUser($"{prefix}.a");
        await CreateUser(prefix);

        var users = await Search(client, prefix);

        Assert.Equal(prefix, users[0].Username);
        Assert.Equal(2, users.Count);
    }

    [Fact]
    public async Task Search_Underscore_IsNotWildcard()
    {
        var prefix = NewPrefix();
        var (client, _) = await CreateUser($"{prefix}_b");
        await CreateUser($"{prefix}xb");

        var users = await Search(client, $"{prefix}_b");

        Assert.Equal($"{prefix}_b", Assert.Single(users).Username);
    }

    [Fact]
    public async Task Search_PercentSign_IsNotWildcard()
    {
        var (client, _) = await CreateUser(NewPrefix());

        Assert.Empty(await Search(client, "%"));
    }

    [Fact]
    public async Task Search_Limit_IsApplied()
    {
        var prefix = NewPrefix();
        var (client, _) = await CreateUser($"{prefix}1");
        await CreateUser($"{prefix}2");
        await CreateUser($"{prefix}3");

        var users = await Search(client, prefix, limit: 2);

        Assert.Equal([$"{prefix}1", $"{prefix}2"], users.Select(u => u.Username));
    }

    [Fact]
    public async Task Search_NothingFound_ReturnsEmptyList()
    {
        var (client, _) = await CreateUser(NewPrefix());

        Assert.Empty(await Search(client, NewPrefix()));
    }

    [Theory]
    [InlineData("/users/search")]
    [InlineData("/users/search?query=")]
    [InlineData("/users/search?query=%20%20")]
    [InlineData("/users/search?query=ok&limit=0")]
    [InlineData("/users/search?query=ok&limit=51")]
    [InlineData("/users/search?query=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Search_InvalidRequest_Returns400(string url)
    {
        var (client, _) = await CreateUser(NewPrefix());

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Profile_OfOtherUser_HasNoPrivateData()
    {
        var (_, owner) = await CreateUser(NewPrefix());
        var (reader, _) = await CreateUser(NewPrefix());

        // Нік у посиланні — теж без урахування регістру.
        var response = await reader.GetAsync($"/users/{owner.User.Username.ToUpperInvariant()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = (await response.ReadEnvelope<PublicProfileResponse>()).Data!;
        Assert.Equal(owner.User.Id, profile.Id);
        Assert.Equal(owner.User.Username, profile.Username);
        Assert.False(profile.IsMe);

        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("email", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("phone", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Profile_Own_IsMe()
    {
        var (client, auth) = await CreateUser(NewPrefix());

        var response = await client.GetAsync($"/users/{auth.User.Username}");

        Assert.True((await response.ReadEnvelope<PublicProfileResponse>()).Data!.IsMe);
    }

    [Fact]
    public async Task PrivateAccount_IsFoundAndHeaderVisible_ButPostsAreForbidden()
    {
        var username = NewPrefix();
        var (owner, _) = await CreateUser(username);
        await owner.PutAsJsonAsync("/users/me", new { username, displayName = "Приватний", isPrivate = true });
        var (stranger, _) = await CreateUser(NewPrefix());

        Assert.Single(await Search(stranger, username));
        var profile = (await (await stranger.GetAsync($"/users/{username}")).ReadEnvelope<PublicProfileResponse>()).Data!;
        Assert.True(profile.IsPrivate);
        Assert.Equal("Приватний", profile.DisplayName);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync($"/users/{username}/posts")).StatusCode);
    }

    [Fact]
    public async Task DeletedUser_IsNotFound()
    {
        var username = NewPrefix();
        var (_, deleted) = await CreateUser(username);
        var (reader, _) = await CreateUser(NewPrefix());
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Users.SingleAsync(u => u.Id == deleted.User.Id)).DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        Assert.Empty(await Search(reader, username));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"/users/{username}")).StatusCode);
    }

    [Fact]
    public async Task Profile_UnknownUser_Returns404()
    {
        var (client, _) = await CreateUser(NewPrefix());

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/users/no_such_user_404")).StatusCode);
    }

    [Theory]
    [InlineData("/users/search?query=ok")]
    [InlineData("/users/someone")]
    public async Task WithoutToken_Returns401(string url)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task ReservedUsername_IsRejected_OnRegisterAndUpdate()
    {
        var (client, _) = await CreateUser(NewPrefix());

        var register = await _factory.CreateClient().PostAsJsonAsync("/auth/register", Registration("Search"));
        var update = await client.PutAsJsonAsync("/users/me", new { username = "search", displayName = "X" });

        Assert.Equal(HttpStatusCode.BadRequest, register.StatusCode);
        Assert.Contains("Username", (await register.ReadEnvelope<object>()).Errors!.Keys);
        Assert.Equal(HttpStatusCode.BadRequest, update.StatusCode);
    }

    // БД спільна для всіх тестів, тож кожен тест шукає за власним унікальним префіксом.
    private static string NewPrefix() => $"p{Guid.NewGuid():N}"[..13];

    private static object Registration(string username) => new
    {
        email = $"{Guid.NewGuid():N}@test.com",
        username,
        displayName = "Test User",
        password = TestClient.Password,
    };

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateUser(string username)
    {
        var auth = await _factory.CreateClient().Register(Registration(username));
        return (_factory.CreateClient().Authorize(auth.AccessToken), auth);
    }

    private static async Task<List<UserSummaryResponse>> Search(HttpClient client, string query, int limit = 20)
    {
        var response = await client.GetAsync($"/users/search?query={Uri.EscapeDataString(query)}&limit={limit}");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<List<UserSummaryResponse>>()).Data!;
    }
}
