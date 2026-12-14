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
public class SavedPostsTests
{
    private readonly ApiFactory _factory;

    public SavedPostsTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Save_SetsState()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, _) = await CreateUser();
        Assert.False(post.IsSaved);

        var save = await Save(reader, post.Id);

        Assert.Equal(post.Id, save.PostId);
        Assert.True(save.IsSaved);
        // Чуже збереження не видно автору чи іншим — лише власник бачить isSaved=true.
        Assert.False((await GetPost(author, post.Id)).IsSaved);
    }

    [Fact]
    public async Task Save_Repeated_StaysTrue()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);

        await Save(client, post.Id);
        var second = await Save(client, post.Id);

        Assert.True(second.IsSaved);
    }

    [Fact]
    public async Task Unsave_RemovesState_AndRepeatedIsSafe()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);
        await Save(client, post.Id);

        var first = await Unsave(client, post.Id);
        var second = await Unsave(client, post.Id);

        Assert.False(first.IsSaved);
        Assert.False(second.IsSaved);
    }

    [Fact]
    public async Task Save_AfterUnsave_WorksAgain()
    {
        var (client, _) = await CreateUser();
        var post = await CreatePost(client);
        await Save(client, post.Id);
        await Unsave(client, post.Id);

        var save = await Save(client, post.Id);

        Assert.True(save.IsSaved);
    }

    [Fact]
    public async Task SavedList_ReturnsOwnSavedPosts_NewestSavedFirst()
    {
        var (author, _) = await CreateUser();
        var first = await CreatePost(author);
        var second = await CreatePost(author);
        var notSaved = await CreatePost(author);
        var (reader, _) = await CreateUser();

        await Save(reader, first.Id);
        await Save(reader, second.Id);

        var saved = await GetSaved(reader, "/users/me/saved?limit=50");

        Assert.Equal([second.Id, first.Id], saved.Items.Select(p => p.Id));
        Assert.DoesNotContain(saved.Items, p => p.Id == notSaved.Id);
        Assert.All(saved.Items, p => Assert.True(p.IsSaved));
    }

    [Fact]
    public async Task SavedList_IsPrivate_DoesNotIncludeOtherUsersSaves()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, _) = await CreateUser();
        await Save(reader, post.Id);

        var authorsSaved = await GetSaved(author, "/users/me/saved?limit=50");

        Assert.Empty(authorsSaved.Items);
    }

    [Fact]
    public async Task SavedList_AfterDeletingPost_DoesNotContainIt()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        await Save(author, post.Id);

        var deleteResponse = await author.DeleteAsync($"/posts/{post.Id}");
        deleteResponse.EnsureSuccessStatusCode();

        var saved = await GetSaved(author, "/users/me/saved?limit=50");
        Assert.Empty(saved.Items);
    }

    [Fact]
    public async Task Save_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().PostAsync($"/posts/{Guid.NewGuid()}/save", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SaveAndUnsave_UnknownOrDeletedPost_Return404()
    {
        var (client, _) = await CreateUser();
        var deleted = await CreatePost(client);
        await client.DeleteAsync($"/posts/{deleted.Id}");

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/posts/{id}/save", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/posts/{id}/save")).StatusCode);
        }
    }

    [Fact]
    public async Task SaveAndUnsave_PrivatePostOfOtherUser_Return403()
    {
        var (owner, ownerAuth) = await CreateUser();
        await owner.PutAsJsonAsync("/users/me",
            new { username = ownerAuth.User.Username, displayName = "Приватний", isPrivate = true });
        var post = await CreatePost(owner);
        var (stranger, _) = await CreateUser();

        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync($"/posts/{post.Id}/save", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.DeleteAsync($"/posts/{post.Id}/save")).StatusCode);
        Assert.True((await Save(owner, post.Id)).IsSaved);
    }

    [Fact]
    public async Task SaveOfDeletedUser_DoesNotAppearInSavedList()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, readerAuth) = await CreateUser();
        await Save(reader, post.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.Id == readerAuth.User.Id);
            user.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        Assert.False((await GetPost(author, post.Id)).IsSaved);
    }

    [Fact]
    public async Task SavedList_PaginatesBySaveTime_WithoutLossOrDuplicates()
    {
        var (author, _) = await CreateUser();
        var (reader, _) = await CreateUser();
        var posts = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            posts.Add((await CreatePost(author)).Id);
        }

        // Зберігаємо у зворотному порядку: час збереження не збігається з часом створення допису.
        foreach (var id in Enumerable.Reverse(posts))
        {
            await Save(reader, id);
        }

        var page1 = await GetSaved(reader, "/users/me/saved?limit=2");
        var page2 = await GetSaved(reader,
            $"/users/me/saved?limit=2&cursor={Uri.EscapeDataString(page1.NextCursor!)}");

        // Новіші збереження зверху: останнім зберегли posts[0].
        Assert.Equal([posts[0], posts[1]], page1.Items.Select(p => p.Id));
        Assert.Equal([posts[2], posts[3]], page2.Items.Select(p => p.Id));
        Assert.Null(page2.NextCursor);
    }

    [Fact]
    public async Task SavedList_HidesPostsThatAreNoLongerVisible()
    {
        var (author, authorAuth) = await CreateUser();
        var post = await CreatePost(author);
        var (reader, readerAuth) = await CreateUser();
        await Save(reader, post.Id);

        // Автор закрив акаунт: допис більше не видно — ні напряму, ні в "Збереженому".
        await author.PutAsJsonAsync("/users/me",
            new { username = authorAuth.User.Username, displayName = "Приватний", isPrivate = true });

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/posts/{post.Id}")).StatusCode);
        Assert.Empty((await GetSaved(reader, "/users/me/saved?limit=50")).Items);

        // Підписку прийнято — допис знову видно, і він знову в "Збереженому".
        await reader.PostAsync($"/users/{authorAuth.User.Username}/follow", null);
        await author.PostAsync($"/users/me/follow-requests/{readerAuth.User.Username}/accept", null);

        Assert.Equal(post.Id, Assert.Single((await GetSaved(reader, "/users/me/saved?limit=50")).Items).Id);
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateUser()
    {
        var auth = await _factory.CreateClient().Register();
        return (_factory.CreateClient().Authorize(auth.AccessToken), auth);
    }

    private static async Task<PostSaveResponse> Save(HttpClient client, Guid postId)
    {
        var response = await client.PostAsync($"/posts/{postId}/save", null);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostSaveResponse>()).Data!;
    }

    private static async Task<PostSaveResponse> Unsave(HttpClient client, Guid postId)
    {
        var response = await client.DeleteAsync($"/posts/{postId}/save");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostSaveResponse>()).Data!;
    }

    private static async Task<PostResponse> GetPost(HttpClient client, Guid postId)
    {
        var response = await client.GetAsync($"/posts/{postId}");
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostResponse>()).Data!;
    }

    private static async Task<CursorPage<PostResponse>> GetSaved(HttpClient client, string url)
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
