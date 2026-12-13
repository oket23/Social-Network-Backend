using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialNetwork.Application.Common.Files;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts;
using SocialNetwork.Application.Posts.Requests;
using SocialNetwork.Application.Posts.Responses;

namespace SocialNetwork.Api.Controllers;

[ApiController]
[Authorize]
[Route("posts")]
[Produces("application/json")]
public class PostsController : ControllerBase
{
    private readonly IPostService _postService;

    public PostsController(IPostService postService)
    {
        _postService = postService;
    }

    /// <summary>
    /// Новий пост (multipart/form-data): поле "caption" і 1–10 полів "files"
    /// (фото: JPEG/PNG/WEBP до 5 МБ; відео: MP4/MOV/WEBM до 50 МБ).
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    // +1 МБ на підпис і службові заголовки multipart; точну перевірку з зрозумілим текстом робить валідатор.
    [RequestSizeLimit(PostMediaFiles.MaxTotalSizeBytes + 1024 * 1024)]
    [ProducesResponseType<ApiSuccessResponse<PostResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromForm] string? caption, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        var request = new CreatePostRequest
        {
            Caption = caption,
            Files = files.Select(f => new FileUpload(f.OpenReadStream(), f.ContentType, f.Length)).ToList(),
        };

        var post = await _postService.Create(request, ct);
        return Ok(new ApiSuccessResponse<PostResponse>(post, "Пост опубліковано."));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiSuccessResponse<PostResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var post = await _postService.GetById(id, ct);
        return Ok(new ApiSuccessResponse<PostResponse>(post));
    }

    /// <summary>Змінити підпис. Лише автор поста.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ApiSuccessResponse<PostResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, UpdatePostRequest request, CancellationToken ct)
    {
        var post = await _postService.Update(id, request, ct);
        return Ok(new ApiSuccessResponse<PostResponse>(post, "Пост оновлено."));
    }

    /// <summary>Видалити пост. Лише автор поста.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType<ApiSuccessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _postService.Delete(id, ct);
        return Ok(new ApiSuccessResponse("Пост видалено."));
    }

    /// <summary>Поставити вподобайку. Повторний запит нічого не змінює (200 з тим самим лічильником).</summary>
    [HttpPost("{id:guid}/like")]
    [ProducesResponseType<ApiSuccessResponse<PostLikeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Like(Guid id, CancellationToken ct)
    {
        var like = await _postService.Like(id, ct);
        return Ok(new ApiSuccessResponse<PostLikeResponse>(like));
    }

    /// <summary>Зняти вподобайку. Повторний запит нічого не змінює (200 з тим самим лічильником).</summary>
    [HttpDelete("{id:guid}/like")]
    [ProducesResponseType<ApiSuccessResponse<PostLikeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unlike(Guid id, CancellationToken ct)
    {
        var like = await _postService.Unlike(id, ct);
        return Ok(new ApiSuccessResponse<PostLikeResponse>(like));
    }

    /// <summary>Зберегти допис. Повторний запит нічого не змінює (200 з тим самим станом).</summary>
    [HttpPost("{id:guid}/save")]
    [ProducesResponseType<ApiSuccessResponse<PostSaveResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(Guid id, CancellationToken ct)
    {
        var save = await _postService.Save(id, ct);
        return Ok(new ApiSuccessResponse<PostSaveResponse>(save));
    }

    /// <summary>Зняти зі збережених. Повторний запит нічого не змінює (200 з тим самим станом).</summary>
    [HttpDelete("{id:guid}/save")]
    [ProducesResponseType<ApiSuccessResponse<PostSaveResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unsave(Guid id, CancellationToken ct)
    {
        var save = await _postService.Unsave(id, ct);
        return Ok(new ApiSuccessResponse<PostSaveResponse>(save));
    }

    /// <summary>Збережені дописи поточного користувача, новіші зверху. Наступна сторінка — ?cursor={nextCursor}.</summary>
    [HttpGet("/users/me/saved")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<PostResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetSavedPosts([FromQuery] GetPostsRequest request, CancellationToken ct)
    {
        var page = await _postService.GetSavedPosts(request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<PostResponse>>(page));
    }

    /// <summary>Стрічка, новіші зверху. Наступна сторінка — ?cursor={nextCursor}.</summary>
    [HttpGet("/feed")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<PostResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetFeed([FromQuery] GetPostsRequest request, CancellationToken ct)
    {
        var page = await _postService.GetFeed(request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<PostResponse>>(page));
    }

    /// <summary>
    /// Reels: дописи, де є хоча б одне відео (media[].type = "video"), новіші зверху.
    /// Ті самі правила видимості, що й у стрічки. Наступна сторінка — ?cursor={nextCursor}.
    /// </summary>
    [HttpGet("/reels")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<PostResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetReels([FromQuery] GetPostsRequest request, CancellationToken ct)
    {
        var page = await _postService.GetReels(request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<PostResponse>>(page));
    }

    /// <summary>Пости користувача (сітка в профілі). Наступна сторінка — ?cursor={nextCursor}.</summary>
    [HttpGet("/users/{username}/posts")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<PostResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserPosts(string username, [FromQuery] GetPostsRequest request, CancellationToken ct)
    {
        var page = await _postService.GetUserPosts(username, request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<PostResponse>>(page));
    }
}
