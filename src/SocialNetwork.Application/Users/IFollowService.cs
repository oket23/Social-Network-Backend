using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Users.Requests;
using SocialNetwork.Application.Users.Responses;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Application.Users;

/// <summary>Підписки. {username} — нік того, на кого підписуються / чий список дивляться.</summary>
public interface IFollowService
{
    /// <summary>
    /// Підписатися. Публічний акаунт → одразу "following", приватний → "requested" (запит власнику).
    /// Повторний виклик нічого не змінює. На себе — 400.
    /// </summary>
    Task<FollowResponse> Follow(string username, CancellationToken ct = default);

    /// <summary>Відписатися або скасувати запит. Повторний виклик нічого не змінює.</summary>
    Task<FollowResponse> Unfollow(string username, CancellationToken ct = default);

    /// <summary>Підписники. У приватного акаунта — лише власнику та його підписникам, інакше 403.</summary>
    Task<CursorPage<UserSummaryResponse>> GetFollowers(
        string username, GetUsersRequest request, CancellationToken ct = default);

    /// <summary>Підписки. У приватного акаунта — лише власнику та його підписникам, інакше 403.</summary>
    Task<CursorPage<UserSummaryResponse>> GetFollowing(
        string username, GetUsersRequest request, CancellationToken ct = default);

    /// <summary>Вхідні запити на підписку поточного користувача.</summary>
    Task<CursorPage<UserSummaryResponse>> GetRequests(GetUsersRequest request, CancellationToken ct = default);

    /// <summary>Прийняти запит від username. Немає такого запиту — 404.</summary>
    Task AcceptRequest(string username, CancellationToken ct = default);

    /// <summary>Відхилити запит від username. Немає такого запиту — 404.</summary>
    Task DeclineRequest(string username, CancellationToken ct = default);

    /// <summary>
    /// Чи бачить viewer дописи, коментарі й списки owner: публічний акаунт — усі,
    /// приватний — власник і прийняті підписники. Єдине місце цього правила для всіх модулів.
    /// </summary>
    Task<bool> CanSeeContent(User owner, Guid viewerId, CancellationToken ct = default);

    /// <summary>Стан підписки viewer на owner.</summary>
    Task<FollowState> GetState(Guid ownerId, Guid viewerId, CancellationToken ct = default);
}
