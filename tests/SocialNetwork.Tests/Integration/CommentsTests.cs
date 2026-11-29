using System.Net;
using System.Net.Http.Json;
using SocialNetwork.Application.Auth.Responses;
using SocialNetwork.Application.Comments.Responses;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Responses;
using SocialNetwork.Tests.Infrastructure;

namespace SocialNetwork.Tests.Integration;

[Collection(ApiCollection.Name)]
public class CommentsTests
{
    private readonly ApiFactory _factory;

    public CommentsTests(ApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<(HttpClient Client, AuthResponse Auth)> CreateUser()
    {
        var auth = await _factory.CreateClient().Register();
        return (_factory.CreateClient().Authorize(auth.AccessToken), auth);
    }

    private static async Task<PostResponse> CreatePost(HttpClient client, string caption = "Пост для коментарів")
    {
        var form = new MultipartFormDataContent { { new StringContent(caption), "caption" } };
        var file = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(file, "files", "photo");

        var response = await client.PostAsync("/posts", form);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<PostResponse>()).Data!;
    }

    private static Task<HttpResponseMessage> PostComment(HttpClient client, Guid postId, string text) =>
        client.PostAsJsonAsync($"/posts/{postId}/comments", new { text });

    private static async Task<CommentResponse> CreateComment(HttpClient client, Guid postId, string text)
    {
        var response = await PostComment(client, postId, text);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<CommentResponse>()).Data!;
    }

    private static async Task<CursorPage<CommentResponse>> GetComments(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.ReadEnvelope<CursorPage<CommentResponse>>()).Data!;
    }

    [Fact]
    public async Task Create_ByAuthorizedUser_ReturnsComment()
    {
        var (author, authAuth) = await CreateUser();
        var post = await CreatePost(author);

        var response = await PostComment(author, post.Id, "Гарне фото!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var comment = (await response.ReadEnvelope<CommentResponse>()).Data!;
        Assert.Equal("Гарне фото!", comment.Text);
        Assert.Equal(post.Id, comment.PostId);
        Assert.Equal(authAuth.User.Username, comment.Author.Username);
        Assert.True(comment.IsMine);
    }

    [Fact]
    public async Task GetByPost_CommentFromOtherUser_IsNotMineForViewer()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var (commenter, _) = await CreateUser();
        await CreateComment(commenter, post.Id, "Коментар іншого користувача");

        var page = await GetComments(author, $"/posts/{post.Id}/comments");

        var comment = Assert.Single(page.Items);
        Assert.False(comment.IsMine);
    }

    [Fact]
    public async Task Create_WithoutToken_Returns401()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);

        var response = await PostComment(_factory.CreateClient(), post.Id, "x");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_EmptyText_Returns400()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);

        var response = await PostComment(author, post.Id, "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Text", (await response.ReadEnvelope<object>()).Errors!.Keys);
    }

    [Fact]
    public async Task Create_BlankText_Returns400()
    {
        // Самі пробіли — теж "порожній" коментар.
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);

        var response = await PostComment(author, post.Id, "   ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_TooLong_Returns400()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);

        var response = await PostComment(author, post.Id, new string('a', 2201));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_OnUnknownPost_Returns404()
    {
        var (author, _) = await CreateUser();

        var response = await PostComment(author, Guid.NewGuid(), "x");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_OnPrivateAccountPost_ByStranger_Returns403()
    {
        var (owner, ownerAuth) = await CreateUser();
        await owner.PutAsJsonAsync("/users/me",
            new { username = ownerAuth.User.Username, displayName = "Приватний", isPrivate = true });
        var post = await CreatePost(owner, "Лише для мене");
        var (stranger, _) = await CreateUser();

        var response = await PostComment(stranger, post.Id, "Можна подивитись?");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetByPost_ReturnsCommentsNewestFirst()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var first = await CreateComment(author, post.Id, "1");
        var second = await CreateComment(author, post.Id, "2");

        var page = await GetComments(author, $"/posts/{post.Id}/comments");

        Assert.Equal([second.Id, first.Id], page.Items.Select(c => c.Id));
    }

    [Fact]
    public async Task GetByPost_UnknownPost_Returns404()
    {
        var (client, _) = await CreateUser();

        var response = await client.GetAsync($"/posts/{Guid.NewGuid()}/comments");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetByPost_PaginatesWithCursor()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var first = await CreateComment(author, post.Id, "1");
        var second = await CreateComment(author, post.Id, "2");
        var third = await CreateComment(author, post.Id, "3");
        var url = $"/posts/{post.Id}/comments?limit=2";

        var page1 = await GetComments(author, url);
        Assert.Equal([third.Id, second.Id], page1.Items.Select(c => c.Id));
        Assert.NotNull(page1.NextCursor);

        var page2 = await GetComments(author, $"{url}&cursor={Uri.EscapeDataString(page1.NextCursor!)}");
        Assert.Equal([first.Id], page2.Items.Select(c => c.Id));
        Assert.Null(page2.NextCursor);
    }

    [Fact]
    public async Task Delete_ByOwner_RemovesComment()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var comment = await CreateComment(author, post.Id, "Видалю");

        var delete = await author.DeleteAsync($"/comments/{comment.Id}");

        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        var remaining = await GetComments(author, $"/posts/{post.Id}/comments");
        Assert.Empty(remaining.Items);
    }

    [Fact]
    public async Task Delete_ByOtherUser_Returns403()
    {
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        var comment = await CreateComment(author, post.Id, "Не трож");
        var (stranger, _) = await CreateUser();

        var delete = await stranger.DeleteAsync($"/comments/{comment.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        var remaining = await GetComments(author, $"/posts/{post.Id}/comments");
        Assert.Single(remaining.Items);
    }

    [Fact]
    public async Task Delete_Unknown_Returns404()
    {
        var (client, _) = await CreateUser();

        var delete = await client.DeleteAsync($"/comments/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task DeletePost_RemovesItsCommentsEverywhere()
    {
        // Головна вимога: видалення допису прибирає і його коментарі з усіх відповідей API.
        var (author, _) = await CreateUser();
        var post = await CreatePost(author);
        await CreateComment(author, post.Id, "Коментар 1");
        await CreateComment(author, post.Id, "Коментар 2");

        var deletePost = await author.DeleteAsync($"/posts/{post.Id}");
        Assert.Equal(HttpStatusCode.OK, deletePost.StatusCode);

        var commentsAfterDelete = await author.GetAsync($"/posts/{post.Id}/comments");
        Assert.Equal(HttpStatusCode.NotFound, commentsAfterDelete.StatusCode);
    }
}
