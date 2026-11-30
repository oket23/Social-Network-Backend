using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialNetwork.Application.Comments;
using SocialNetwork.Application.Comments.Requests;
using SocialNetwork.Application.Comments.Responses;
using SocialNetwork.Application.Common.Responses;

namespace SocialNetwork.Api.Controllers;

[ApiController]
[Authorize]
[Produces("application/json")]
public class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;

    public CommentsController(ICommentService commentService)
    {
        _commentService = commentService;
    }

    /// <summary>Новий коментар під дописом.</summary>
    [HttpPost("/posts/{postId:guid}/comments")]
    [ProducesResponseType<ApiSuccessResponse<CommentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(Guid postId, CreateCommentRequest request, CancellationToken ct)
    {
        var comment = await _commentService.Create(postId, request, ct);
        return Ok(new ApiSuccessResponse<CommentResponse>(comment, "Коментар додано."));
    }

    /// <summary>Коментарі допису, новіші зверху. Наступна сторінка — ?cursor={nextCursor}.</summary>
    [HttpGet("/posts/{postId:guid}/comments")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<CommentResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByPost(Guid postId, [FromQuery] GetCommentsRequest request, CancellationToken ct)
    {
        var page = await _commentService.GetByPost(postId, request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<CommentResponse>>(page));
    }

    /// <summary>Видалити коментар. Лише автор.</summary>
    [HttpDelete("/comments/{id:guid}")]
    [ProducesResponseType<ApiSuccessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _commentService.Delete(id, ct);
        return Ok(new ApiSuccessResponse("Коментар видалено."));
    }
}
