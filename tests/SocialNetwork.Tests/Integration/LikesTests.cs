using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SocialNetwork.Application.Auth.Responses;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Responses;
using SocialNetwork.Infrastructure.Persistence;
using SocialNetwork.Tests.Infrastructure;

namespace SocialNetwork.Tests.Integration;

[Collection(ApiCollection.Name)]
public class LikesTests
{
    private readonly ApiFactory _factory;

    public LikesTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Like_IncreasesCounter_AndSetsState()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, _) = await CreateUser();
        Assert.Equal(0, post.LikesCount);
        Assert.False(post.IsLiked);

        var like = await Like(reader, post.Id);

        Assert.Equal(post.Id, like.PostId);
        Assert.Equal(1, like.LikesCount);
        Assert.True(like.IsLiked);
    }

    [Fact]
    public async Task Like_Repeated_DoesNotIncreaseCounter()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);

        await Like(client, post.Id);
        var second = await Like(client, post.Id);

        Assert.Equal(1, second.LikesCount);
        Assert.True(second.IsLiked);
    }

    [Fact]
    public async Task Like_ConcurrentRequests_AllSucceed_AndCountOnce()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => client.PostAsync($"/posts/{post.Id}/like", null)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, (await GetPost(client, post.Id)).LikesCount);
    }

    [Fact]
    public async Task Unlike_DecreasesCounter_AndRepeatedIsSafe()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);
        await Like(client, post.Id);

        var first = await Unlike(client, post.Id);
        var second = await Unlike(client, post.Id);

        Assert.Equal(0, first.LikesCount);
        Assert.False(first.IsLiked);
        Assert.Equal(0, second.LikesCount);
        Assert.False(second.IsLiked);
    }

    [Fact]
    public async Task Like_AfterUnlike_WorksAgain()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);
        await Like(client, post.Id);
        await Unlike(client, post.Id);

        var like = await Like(client, post.Id);

        Assert.Equal(1, like.LikesCount);
        Assert.True(like.IsLiked);
    }

    [Fact]
    public async Task Unlike_RemovesOnlyOwnLike()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (other, _) = await CreateUser();
        await Like(author, post.Id);
        var both = await Like(other, post.Id);
        Assert.Equal(2, both.LikesCount);

        var afterUnlike = await Unlike(other, post.Id);

        Assert.Equal(1, afterUnlike.LikesCount);
        Assert.True((await GetPost(author, post.Id)).IsLiked);
    }

    [Fact]
    public async Task LikeState_IsReturned_InFeedPostAndProfile()
    {
        var (author, authorAuth) = await CreateUser();
        var liked = await CreatePost(author);
        var notLiked = await CreatePost(author);
        var (reader, _) = await CreateUser();
        await Like(reader, liked.Id);

        foreach (var url in new[] { "/feed?limit=50", $"/users/{authorAuth.User.Username}/posts" })
        {
            var forReader = (await GetPage(reader, url)).Items;
            var likedItem = Assert.Single(forReader, p => p.Id == liked.Id);
            Assert.Equal(1, likedItem.LikesCount);
            Assert.True(likedItem.IsLiked);
            var notLikedItem = Assert.Single(forReader, p => p.Id == notLiked.Id);
            Assert.Equal(0, notLikedItem.LikesCount);
            Assert.False(notLikedItem.IsLiked);

            // Лічильник спільний, а стан сердечка — у кожного свій.
            var forAuthor = Assert.Single((await GetPage(author, url)).Items, p => p.Id == liked.Id);
            Assert.Equal(1, forAuthor.LikesCount);
            Assert.False(forAuthor.IsLiked);
        }

        var details = await GetPost(reader, liked.Id);
        Assert.Equal(1, details.LikesCount);
        Assert.True(details.IsLiked);
    }

    [Fact]
    public async Task UpdateCaption_KeepsLikes()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);
        await Like(client, post.Id);

        var response = await client.PutAsJsonAsync($"/posts/{post.Id}", new { caption = "Новий підпис" });

        var updated = (await response.ReadEnvelope<PostResponse>()).Data!;
        Assert.Equal(1, updated.LikesCount);
        Assert.True(updated.IsLiked);
    }

    [Fact]
    public async Task Like_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync($"/posts/{Guid.NewGuid()}/like", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LikeAndUnlike_UnknownOrDeletedPost_Return404()
    {
        var (client, _) = await CreateUser();
        var deleted = await CreatePost(client);
        await client.DeleteAsync($"/posts/{deleted.Id}");

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/posts/{id}/like", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/posts/{id}/like")).StatusCode);
        }
    }

    [Fact]
    public async Task LikeAndUnlike_PrivatePostOfOtherUser_Return403()
    {
        var (owner, ownerAuth) = await CreateUser();
        await owner.PutAsJsonAsync("/users/me",
            new { username = ownerAuth.User.Username, displayName = "Приватний", isPrivate = true });
        var post = await CreatePost(owner);
        var (stranger, _) = await CreateUser();

        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync($"/posts/{post.Id}/like", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.DeleteAsync($"/posts/{post.Id}/like")).StatusCode);
        Assert.Equal(1, (await Like(owner, post.Id)).LikesCount);
    }

    [Fact]
    public async Task LikeOfDeletedUser_IsNotCounted()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, readerAuth) = await CreateUser();
        await Like(reader, post.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.Id == readerAuth.User.Id);
            user.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        Assert.Equal(0, (await GetPost(author, post.Id)).LikesCount);
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateUser()
    {
        var auth = await _factory.CreateClient().Register();
        return (_factory.CreateClient().Authorize(auth.AccessToken), auth);
    }

    private static async Task<PostLikeResponse> Like(HttpClient client, Guid postId)
    {
        var response = await client.PostAsync($"/posts/{postId}/like", null);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostLikeResponse>()).Data!;
    }

    private static async Task<PostLikeResponse> Unlike(HttpClient client, Guid postId)
    {
        var response = await client.DeleteAsync($"/posts/{postId}/like");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostLikeResponse>()).Data!;
    }

    private static async Task<PostResponse> GetPost(HttpClient client, Guid postId)
    {
        var response = await client.GetAsync($"/posts/{postId}");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostResponse>()).Data!;
    }

    private static async Task<CursorPage<PostResponse>> GetPage(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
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
