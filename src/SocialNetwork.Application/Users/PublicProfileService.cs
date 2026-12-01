using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Common.Exceptions;
using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;

namespace SocialNetwork.Application.Users;

public class PublicProfileService : IPublicProfileService
{
    public const int MaxSearchResults = 50;

    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUser;

    public PublicProfileService(IUserRepository userRepository, ICurrentUserService currentUser)
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<UserSearchResponse>> Search(SearchUsersRequest request, CancellationToken ct = default)
    {
        // Порожній запит відсіює валідатор.
        var users = await _userRepository.SearchByUsername(request.Query!.Trim(), request.Limit, ct);
        return users.Select(u => u.ToSearchResponse()).ToList();
    }

    public async Task<PublicProfileResponse> GetByUsername(string username, CancellationToken ct = default)
    {
        var user = await _userRepository.FindByUsername(username, ct)
            ?? throw new NotFoundException("Користувача не знайдено.");

        return user.ToPublicProfileResponse(_currentUser.GetCurrentUserId());
    }
}
