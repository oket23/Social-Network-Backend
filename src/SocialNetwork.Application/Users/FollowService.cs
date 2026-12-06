using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Common.Exceptions;
using SocialNetwork.Application.Common.Pagination;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Application.Users;

public class FollowService : IFollowService
{
    public const int MaxPageSize = 50;

    private const string UserNotFoundMessage = "Користувача не знайдено.";

    private readonly IFollowRepository _followRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUser;

    public FollowService(
        IFollowRepository followRepository,
        IUserRepository userRepository,
        ICurrentUserService currentUser)
    {
        _followRepository = followRepository;
        _userRepository = userRepository;
        _currentUser = currentUser;
    }

    public async Task<FollowResponse> Follow(string username, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var target = await GetUser(username, ct);

        if (target.Id == viewerId)
        {
            throw new BadRequestException("Не можна підписатися на себе.");
        }

        var status = target.IsPrivate ? FollowStatus.Pending : FollowStatus.Accepted;
        await _followRepository.Add(viewerId, target.Id, status, ct);

        return await GetFollowResponse(target.Id, viewerId, ct);
    }

    public async Task<FollowResponse> Unfollow(string username, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var target = await GetUser(username, ct);

        await _followRepository.Remove(viewerId, target.Id, ct);

        return await GetFollowResponse(target.Id, viewerId, ct);
    }

    public async Task<CursorPage<UserSummaryResponse>> GetFollowers(
        string username, GetUsersRequest request, CancellationToken ct = default)
    {
        var owner = await GetVisibleOwner(username, ct);
        var rows = await _followRepository.GetFollowers(
            owner.Id, FollowStatus.Accepted, TimeIdCursor.Decode(request.Cursor), request.Limit + 1, ct);
        return ToPage(rows, request.Limit);
    }

    public async Task<CursorPage<UserSummaryResponse>> GetFollowing(
        string username, GetUsersRequest request, CancellationToken ct = default)
    {
        var owner = await GetVisibleOwner(username, ct);
        var rows = await _followRepository.GetFollowing(
            owner.Id, TimeIdCursor.Decode(request.Cursor), request.Limit + 1, ct);
        return ToPage(rows, request.Limit);
    }

    public async Task<CursorPage<UserSummaryResponse>> GetRequests(GetUsersRequest request, CancellationToken ct = default)
    {
        var rows = await _followRepository.GetFollowers(
            _currentUser.GetCurrentUserId(), FollowStatus.Pending, TimeIdCursor.Decode(request.Cursor),
            request.Limit + 1, ct);
        return ToPage(rows, request.Limit);
    }

    public async Task AcceptRequest(string username, CancellationToken ct = default)
    {
        var follower = await GetUser(username, ct);
        if (!await _followRepository.AcceptRequest(follower.Id, _currentUser.GetCurrentUserId(), ct))
        {
            throw new NotFoundException("Запит на підписку не знайдено.");
        }
    }

    public async Task DeclineRequest(string username, CancellationToken ct = default)
    {
        var follower = await GetUser(username, ct);
        if (!await _followRepository.DeclineRequest(follower.Id, _currentUser.GetCurrentUserId(), ct))
        {
            throw new NotFoundException("Запит на підписку не знайдено.");
        }
    }

    public async Task<bool> CanSeeContent(User owner, Guid viewerId, CancellationToken ct = default) =>
        !owner.IsPrivate
        || owner.Id == viewerId
        || await _followRepository.GetStatus(viewerId, owner.Id, ct) == FollowStatus.Accepted;

    public async Task<FollowState> GetState(Guid ownerId, Guid viewerId, CancellationToken ct = default) =>
        await _followRepository.GetStatus(viewerId, ownerId, ct) switch
        {
            FollowStatus.Accepted => FollowState.Following,
            FollowStatus.Pending => FollowState.Requested,
            _ => FollowState.None,
        };

    private async Task<FollowResponse> GetFollowResponse(Guid targetId, Guid viewerId, CancellationToken ct)
    {
        var (followers, _) = await _followRepository.GetCounts(targetId, ct);
        return new FollowResponse { Status = await GetState(targetId, viewerId, ct), FollowersCount = followers };
    }

    private async Task<User> GetUser(string username, CancellationToken ct) =>
        await _userRepository.FindByUsername(username, ct) ?? throw new NotFoundException(UserNotFoundMessage);

    /// <summary>Списки приватного акаунта бачать лише власник і його підписники (як і дописи).</summary>
    private async Task<User> GetVisibleOwner(string username, CancellationToken ct)
    {
        var owner = await GetUser(username, ct);
        if (!await CanSeeContent(owner, _currentUser.GetCurrentUserId(), ct))
        {
            throw new ForbiddenException("Це приватний акаунт.");
        }

        return owner;
    }

    /// <summary>Репозиторій повертає limit + 1 рядок: якщо "зайвий" є — існує наступна сторінка.</summary>
    private static CursorPage<UserSummaryResponse> ToPage(List<(User User, DateTime FollowedAt)> rows, int limit)
    {
        var page = rows.Take(limit).ToList();
        return new CursorPage<UserSummaryResponse>
        {
            Items = page.Select(r => r.User.ToSummaryResponse()).ToList(),
            NextCursor = rows.Count > limit ? TimeIdCursor.Encode(page[^1].FollowedAt, page[^1].User.Id) : null,
        };
    }
}
