using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Users;
using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;

namespace SocialNetwork.Api.Controllers;

/// <summary>Підписки: підписатися/відписатися, списки, запити на підписку на приватний акаунт.</summary>
[ApiController]
[Authorize]
[Route("users")]
[Produces("application/json")]
public class FollowsController : ControllerBase
{
    private readonly IFollowService _followService;

    public FollowsController(IFollowService followService)
    {
        _followService = followService;
    }

    /// <summary>
    /// Підписатися. Публічний акаунт → status "following", приватний → "requested" (до схвалення власником).
    /// Повторний запит нічого не змінює.
    /// </summary>
    [HttpPost("{username}/follow")]
    [ProducesResponseType<ApiSuccessResponse<FollowResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Follow(string username, CancellationToken ct)
    {
        var result = await _followService.Follow(username, ct);
        return Ok(new ApiSuccessResponse<FollowResponse>(result));
    }

    /// <summary>Відписатися або скасувати запит. Повторний запит нічого не змінює.</summary>
    [HttpDelete("{username}/follow")]
    [ProducesResponseType<ApiSuccessResponse<FollowResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unfollow(string username, CancellationToken ct)
    {
        var result = await _followService.Unfollow(username, ct);
        return Ok(new ApiSuccessResponse<FollowResponse>(result));
    }

    /// <summary>Підписники, новіші зверху. Приватний акаунт — лише власнику та підписникам.</summary>
    [HttpGet("{username}/followers")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<UserSummaryResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFollowers(string username, [FromQuery] GetUsersRequest request, CancellationToken ct)
    {
        var page = await _followService.GetFollowers(username, request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<UserSummaryResponse>>(page));
    }

    /// <summary>Підписки, новіші зверху. Приватний акаунт — лише власнику та підписникам.</summary>
    [HttpGet("{username}/following")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<UserSummaryResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFollowing(string username, [FromQuery] GetUsersRequest request, CancellationToken ct)
    {
        var page = await _followService.GetFollowing(username, request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<UserSummaryResponse>>(page));
    }

    /// <summary>Вхідні запити на підписку (для приватного акаунта).</summary>
    [HttpGet("me/follow-requests")]
    [ProducesResponseType<ApiSuccessResponse<CursorPage<UserSummaryResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRequests([FromQuery] GetUsersRequest request, CancellationToken ct)
    {
        var page = await _followService.GetRequests(request, ct);
        return Ok(new ApiSuccessResponse<CursorPage<UserSummaryResponse>>(page));
    }

    [HttpPost("me/follow-requests/{username}/accept")]
    [ProducesResponseType<ApiSuccessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AcceptRequest(string username, CancellationToken ct)
    {
        await _followService.AcceptRequest(username, ct);
        return Ok(new ApiSuccessResponse("Запит прийнято."));
    }

    [HttpDelete("me/follow-requests/{username}")]
    [ProducesResponseType<ApiSuccessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeclineRequest(string username, CancellationToken ct)
    {
        await _followService.DeclineRequest(username, ct);
        return Ok(new ApiSuccessResponse("Запит відхилено."));
    }
}
