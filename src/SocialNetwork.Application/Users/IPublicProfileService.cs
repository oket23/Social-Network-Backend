using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;

namespace SocialNetwork.Application.Users;

/// <summary>Чужі профілі: пошук за ніком і публічна сторінка.</summary>
public interface IPublicProfileService
{
    /// <summary>Користувачі, чий нік починається з запиту. Спершу точний збіг, далі за алфавітом.</summary>
    Task<IReadOnlyList<UserSummaryResponse>> Search(SearchUsersRequest request, CancellationToken ct = default);

    Task<PublicProfileResponse> GetByUsername(string username, CancellationToken ct = default);
}
