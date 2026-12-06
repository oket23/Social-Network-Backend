using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SocialNetwork.Application.Auth.Responses;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Responses;
using SocialNetwork.Domain.Posts;
using SocialNetwork.Tests.Infrastructure;

namespace SocialNetwork.Tests.Integration;

[Collection(ApiCollection.Name)]
public class ReelsTests
{
    private readonly ApiFactory _factory;

    public ReelsTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Reels_ContainOnlyPostsWithVideo()
    {
        var (author, _) = await CreateUser();
        var video = await CreatePost(author, "video/mp4");
        var mixed = await CreatePost(author, "image/png", "video/webm");
        var photo = await CreatePost(author, "image/png");
        var (reader, _) = await CreateUser();

        var reels = await GetReels(reader);

        Assert.Contains(reels.Items, p => p.Id == video.Id);
        Assert.Contains(reels.Items, p => p.Id == mixed.Id);
        Assert.DoesNotContain(reels.Items, p => p.Id == photo.Id);
        Assert.All(reels.Items, p => Assert.Contains(p.Media, m => m.Type == MediaType.Video));
    }

    [Fact]
    public async Task Reels_AreNewestFirst_WithCursorPagination()
    {
        var (author, auth) = await CreateUser();
        var (reader, _) = await CreateUser();
        var mine = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            mine.Add((await CreatePost(author, "video/mp4")).Id);
        }

        // Збираємо кілька сторінок по 2: інші тести теж створюють відео, тож перевіряємо порядок саме наших.
        var seen = new List<PostResponse>();
        string? cursor = null;
        do
        {
            var url = "/reels?limit=2" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var page = await GetReels(reader, url);
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null && seen.Count(p => mine.Contains(p.Id)) < 3);

        Assert.Equal(seen.Count, seen.Select(p => p.Id).Distinct().Count());
        Assert.Equal([mine[2], mine[1], mine[0]], seen.Where(p => p.Author.Id == auth.User.Id).Select(p => p.Id));
    }

    [Fact]
    public async Task Reels_ReturnLikeState()
    {
        var (author, _) = await CreateUser();
        var video = await CreatePost(author, "video/mp4");
        var (reader, _) = await CreateUser();
        await reader.PostAsync($"/posts/{video.Id}/like", null);

        var item = Assert.Single((await GetReels(reader)).Items, p => p.Id == video.Id);

        Assert.Equal(1, item.LikesCount);
        Assert.True(item.IsLiked);
        Assert.False(item.IsMine);
    }

    [Fact]
    public async Task Reels_PrivateAccount_VisibleOnlyToOwnerAndAcceptedFollowers()
    {
        var (owner, ownerAuth) = await CreateUser();
        var username = ownerAuth.User.Username;
        await owner.PutAsJsonAsync("/users/me", new { username, displayName = "Приватний", isPrivate = true });
        var video = await CreatePost(owner, "video/mp4");
        var (fan, fanAuth) = await CreateUser();

        Assert.Contains((await GetReels(owner)).Items, p => p.Id == video.Id);
        Assert.DoesNotContain((await GetReels(fan)).Items, p => p.Id == video.Id);

        await fan.PostAsync($"/users/{username}/follow", null);
        Assert.DoesNotContain((await GetReels(fan)).Items, p => p.Id == video.Id);

        await owner.PostAsync($"/users/me/follow-requests/{fanAuth.User.Username}/accept", null);
        Assert.Contains((await GetReels(fan)).Items, p => p.Id == video.Id);
    }

    [Fact]
    public async Task Reels_DeletedPost_Disappears()
    {
        var (author, _) = await CreateUser();
        var video = await CreatePost(author, "video/mp4");
        var (reader, _) = await CreateUser();
        Assert.Contains((await GetReels(reader)).Items, p => p.Id == video.Id);

        await author.DeleteAsync($"/posts/{video.Id}");

        Assert.DoesNotContain((await GetReels(reader)).Items, p => p.Id == video.Id);
    }

    [Theory]
    [InlineData("/reels?limit=0")]
    [InlineData("/reels?limit=51")]
    [InlineData("/reels?cursor=not-a-cursor")]
    public async Task Reels_InvalidRequest_Returns400(string url)
    {
        var (client, _) = await CreateUser();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Reels_WithoutToken_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/reels")).StatusCode);
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateUser()
    {
        var auth = await _factory.CreateClient().Register();
        return (_factory.CreateClient().Authorize(auth.AccessToken), auth);
    }

    private static async Task<CursorPage<PostResponse>> GetReels(HttpClient client, string url = "/reels?limit=50")
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<CursorPage<PostResponse>>()).Data!;
    }

    private static async Task<PostResponse> CreatePost(HttpClient client, params string[] contentTypes)
    {
        var form = new MultipartFormDataContent { { new StringContent("Допис"), "caption" } };
        foreach (var contentType in contentTypes)
        {
            var file = new ByteArrayContent([0x00, 0x00, 0x00, 0x18, 1, 2, 3]);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "files", "file");
        }

        var response = await client.PostAsync("/posts", form);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostResponse>()).Data!;
    }
}
