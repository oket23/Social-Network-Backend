using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Common.Exceptions;
using SocialNetwork.Application.Posts;
using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;

namespace SocialNetwork.Application.Users;

public class PublicProfileService : IPublicProfileService
{
    public const int MaxSearchResults = 50;

    private readonly IUserRepository _userRepository;
    private readonly IFollowRepository _followRepository;
    private readonly IFollowService _followService;
    private readonly IPostService _postService;
    private readonly ICurrentUserService _currentUser;

    public PublicProfileService(
        IUserRepository userRepository,
        IFollowRepository followRepository,
        IFollowService followService,
        IPostService postService,
        ICurrentUserService currentUser)
    {
        _userRepository = userRepository;
        _followRepository = followRepository;
        _followService = followService;
        _postService = postService;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<UserSummaryResponse>> Search(SearchUsersRequest request, CancellationToken ct = default)
    {
        // Порожній запит відсіює валідатор.
        var users = await _userRepository.SearchByUsername(request.Query!.Trim(), request.Limit, ct);
        return users.Select(u => u.ToSummaryResponse()).ToList();
    }

    public async Task<PublicProfileResponse> GetByUsername(string username, CancellationToken ct = default)
    {
        var user = await _userRepository.FindByUsername(username, ct)
            ?? throw new NotFoundException("Користувача не знайдено.");

        var viewerId = _currentUser.GetCurrentUserId();
        var profile = user.ToPublicProfileResponse(viewerId);

        // Лічильники видно всім, навіть у приватного акаунта (як в Instagram) — закриті лише самі списки.
        (profile.FollowersCount, profile.FollowingCount) = await _followRepository.GetCounts(user.Id, ct);
        profile.PostsCount = await _postService.CountByAuthor(user.Id, ct);
        profile.FollowStatus = await _followService.GetState(user.Id, viewerId, ct);

        return profile;
    }
}
