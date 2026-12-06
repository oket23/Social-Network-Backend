using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialNetwork.Application.Auth.Responses;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Responses;
using SocialNetwork.Application.Users.Responses;
using SocialNetwork.Infrastructure.Persistence;
using SocialNetwork.Tests.Infrastructure;

namespace SocialNetwork.Tests.Integration;

[Collection(ApiCollection.Name)]
public class FollowsTests
{
    private readonly ApiFactory _factory;

    public FollowsTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Follow_PublicAccount_IsImmediate_AndRepeatIsSafe()
    {
        var (_, target) = await CreateUser();
        var (client, _) = await CreateUser();

        var first = await Follow(client, target.Username);
        var second = await Follow(client, target.Username);

        Assert.Equal(FollowState.Following, first.Status);
        Assert.Equal(1, first.FollowersCount);
        Assert.Equal(FollowState.Following, second.Status);
        Assert.Equal(1, second.FollowersCount);
    }

    [Fact]
    public async Task Follow_ConcurrentRequests_AllSucceed_AndCountOnce()
    {
        var (_, target) = await CreateUser();
        var (client, _) = await CreateUser();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => client.PostAsync($"/users/{target.Username}/follow", null)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, (await GetProfile(client, target.Username)).FollowersCount);
    }

    [Fact]
    public async Task Unfollow_RemovesFollow_AndRepeatIsSafe()
    {
        var (_, target) = await CreateUser();
        var (client, _) = await CreateUser();
        await Follow(client, target.Username);

        var first = await Unfollow(client, target.Username);
        var second = await Unfollow(client, target.Username);

        Assert.Equal(FollowState.None, first.Status);
        Assert.Equal(0, first.FollowersCount);
        Assert.Equal(FollowState.None, second.Status);
    }

    [Fact]
    public async Task Follow_Self_Returns400_AndUnknownUser_Returns404()
    {
        var (client, me) = await CreateUser();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/users/{me.Username}/follow", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/users/no_such_user_404/follow", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/users/no_such_user_404/follow")).StatusCode);
    }

    [Theory]
    [InlineData("POST", "/users/someone/follow")]
    [InlineData("GET", "/users/someone/followers")]
    [InlineData("GET", "/users/me/follow-requests")]
    public async Task WithoutToken_Returns401(string method, string url)
    {
        var response = await _factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Profile_HasCountsAndFollowStatus()
    {
        var (owner, ownerUser) = await CreateUser();
        await CreatePost(owner);
        await CreatePost(owner);
        var (reader, readerUser) = await CreateUser();
        await Follow(reader, ownerUser.Username);
        await Follow(owner, readerUser.Username);

        var forReader = await GetProfile(reader, ownerUser.Username);
        var forOwner = await GetProfile(owner, ownerUser.Username);

        Assert.Equal(2, forReader.PostsCount);
        Assert.Equal(1, forReader.FollowersCount);
        Assert.Equal(1, forReader.FollowingCount);
        Assert.Equal(FollowState.Following, forReader.FollowStatus);
        Assert.True(forOwner.IsMe);
        Assert.Equal(FollowState.None, forOwner.FollowStatus);

        var json = await (await reader.GetAsync($"/users/{ownerUser.Username}")).Content.ReadAsStringAsync();
        Assert.Contains("\"followStatus\":\"following\"", json);
    }

    [Fact]
    public async Task Lists_ShowFollowersAndFollowing_WithCursorPagination()
    {
        var (_, target) = await CreateUser();
        var followers = new List<UserSummaryResponse>();
        for (var i = 0; i < 3; i++)
        {
            var (client, user) = await CreateUser();
            await Follow(client, target.Username);
            followers.Add(user);
        }

        var (viewer, _) = await CreateUser();
        var page1 = await GetPage(viewer, $"/users/{target.Username}/followers?limit=2");
        Assert.Equal([followers[2].Id, followers[1].Id], page1.Items.Select(u => u.Id));
        Assert.NotNull(page1.NextCursor);

        var page2 = await GetPage(viewer,
            $"/users/{target.Username}/followers?limit=2&cursor={Uri.EscapeDataString(page1.NextCursor!)}");
        Assert.Equal([followers[0].Id], page2.Items.Select(u => u.Id));
        Assert.Null(page2.NextCursor);

        var following = await GetPage(viewer, $"/users/{followers[0].Username}/following");
        Assert.Equal(target.Id, Assert.Single(following.Items).Id);
    }

    [Fact]
    public async Task PrivateAccount_FollowIsRequest_UntilAccepted_ThenContentVisible()
    {
        var (owner, ownerUser) = await CreateUser(isPrivate: true);
        var post = await CreatePost(owner);
        var (fan, fanUser) = await CreateUser();

        var requested = await Follow(fan, ownerUser.Username);
        Assert.Equal(FollowState.Requested, requested.Status);
        Assert.Equal(0, requested.FollowersCount);
        Assert.Equal(FollowState.Requested, (await GetProfile(fan, ownerUser.Username)).FollowStatus);

        // Поки запит не прийнято — дописи, списки, вподобайки й коментарі закриті.
        Assert.Equal(HttpStatusCode.Forbidden, (await fan.GetAsync($"/users/{ownerUser.Username}/posts")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fan.GetAsync($"/posts/{post.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fan.GetAsync($"/users/{ownerUser.Username}/followers")).StatusCode);
        Assert.DoesNotContain((await GetFeed(fan)).Items, p => p.Id == post.Id);

        var requests = await GetPage(owner, "/users/me/follow-requests");
        Assert.Equal(fanUser.Id, Assert.Single(requests.Items).Id);
        var accept = await owner.PostAsync($"/users/me/follow-requests/{fanUser.Username}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        var profile = await GetProfile(fan, ownerUser.Username);
        Assert.Equal(FollowState.Following, profile.FollowStatus);
        Assert.Equal(1, profile.FollowersCount);
        Assert.Empty((await GetPage(owner, "/users/me/follow-requests")).Items);
        Assert.Equal(HttpStatusCode.OK, (await fan.GetAsync($"/users/{ownerUser.Username}/posts")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fan.GetAsync($"/posts/{post.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fan.PostAsync($"/posts/{post.Id}/like", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await fan.PostAsJsonAsync($"/posts/{post.Id}/comments", new { text = "Привіт!" })).StatusCode);
        Assert.Contains((await GetFeed(fan)).Items, p => p.Id == post.Id);

        // Відписався — знову закрито.
        await Unfollow(fan, ownerUser.Username);
        Assert.Equal(HttpStatusCode.Forbidden, (await fan.GetAsync($"/posts/{post.Id}")).StatusCode);
        Assert.DoesNotContain((await GetFeed(fan)).Items, p => p.Id == post.Id);
    }

    [Fact]
    public async Task PrivateAccount_DeclineAndCancelRequest()
    {
        var (owner, ownerUser) = await CreateUser(isPrivate: true);
        var (fan1, fan1User) = await CreateUser();
        var (fan2, _) = await CreateUser();
        await Follow(fan1, ownerUser.Username);
        await Follow(fan2, ownerUser.Username);

        var decline = await owner.DeleteAsync($"/users/me/follow-requests/{fan1User.Username}");
        var cancel = await Unfollow(fan2, ownerUser.Username);

        Assert.Equal(HttpStatusCode.OK, decline.StatusCode);
        Assert.Equal(FollowState.None, cancel.Status);
        Assert.Equal(FollowState.None, (await GetProfile(fan1, ownerUser.Username)).FollowStatus);
        Assert.Empty((await GetPage(owner, "/users/me/follow-requests")).Items);

        // Повторно прийняти чи відхилити вже нічого.
        Assert.Equal(HttpStatusCode.NotFound,
            (await owner.PostAsync($"/users/me/follow-requests/{fan1User.Username}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await owner.DeleteAsync($"/users/me/follow-requests/{fan1User.Username}")).StatusCode);
    }

    [Fact]
    public async Task AcceptedFollow_IsNotTurnedBackIntoRequest()
    {
        var (owner, ownerUser) = await CreateUser();
        var (fan, _) = await CreateUser();
        await Follow(fan, ownerUser.Username);
        await SetPrivate(owner, ownerUser.Username, true);

        var again = await Follow(fan, ownerUser.Username);

        Assert.Equal(FollowState.Following, again.Status);
    }

    [Fact]
    public async Task BecomingPublic_AcceptsPendingRequests()
    {
        var (owner, ownerUser) = await CreateUser(isPrivate: true);
        var (fan, _) = await CreateUser();
        await Follow(fan, ownerUser.Username);

        await SetPrivate(owner, ownerUser.Username, false);

        var profile = await GetProfile(fan, ownerUser.Username);
        Assert.Equal(FollowState.Following, profile.FollowStatus);
        Assert.Equal(1, profile.FollowersCount);
    }

    [Fact]
    public async Task DeletedFollower_IsNotCountedOrListed()
    {
        var (_, target) = await CreateUser();
        var (fan, fanUser) = await CreateUser();
        await Follow(fan, target.Username);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Users.SingleAsync(u => u.Id == fanUser.Id)).DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        var (viewer, _) = await CreateUser();
        Assert.Equal(0, (await GetProfile(viewer, target.Username)).FollowersCount);
        Assert.Empty((await GetPage(viewer, $"/users/{target.Username}/followers")).Items);
    }

    private async Task<(HttpClient Client, UserSummaryResponse User)> CreateUser(bool isPrivate = false)
    {
        var auth = await _factory.CreateClient().Register();
        var client = _factory.CreateClient().Authorize(auth.AccessToken);
        if (isPrivate)
        {
            await SetPrivate(client, auth.User.Username, true);
        }

        return (client, new UserSummaryResponse { Id = auth.User.Id, Username = auth.User.Username, DisplayName = "" });
    }

    private static async Task SetPrivate(HttpClient client, string username, bool isPrivate) =>
        (await client.PutAsJsonAsync("/users/me", new { username, displayName = "Test User", isPrivate }))
        .EnsureSuccessStatusCode();

    private static async Task<FollowResponse> Follow(HttpClient client, string username)
    {
        var response = await client.PostAsync($"/users/{username}/follow", null);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<FollowResponse>()).Data!;
    }

    private static async Task<FollowResponse> Unfollow(HttpClient client, string username)
    {
        var response = await client.DeleteAsync($"/users/{username}/follow");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<FollowResponse>()).Data!;
    }

    private static async Task<PublicProfileResponse> GetProfile(HttpClient client, string username)
    {
        var response = await client.GetAsync($"/users/{username}");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PublicProfileResponse>()).Data!;
    }

    private static async Task<CursorPage<UserSummaryResponse>> GetPage(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<CursorPage<UserSummaryResponse>>()).Data!;
    }

    private static async Task<CursorPage<PostResponse>> GetFeed(HttpClient client)
    {
        var response = await client.GetAsync("/feed?limit=50");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<CursorPage<PostResponse>>()).Data!;
    }

    private static async Task<PostResponse> CreatePost(HttpClient client)
    {
        var file = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent { { new StringContent("Допис"), "caption" }, { file, "files", "photo.png" } };

        var response = await client.PostAsync("/posts", form);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostResponse>()).Data!;
    }
}
