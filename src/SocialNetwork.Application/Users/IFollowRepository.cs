using SocialNetwork.Domain.Users;

namespace SocialNetwork.Application.Users;

/// <summary>
/// Не IRepository: усі зміни — одразу один атомарний SQL-запит (без UnitOfWork),
/// щоб два одночасні натискання «Підписатися» не дали помилку дубля ключа (як із вподобайками).
/// </summary>
public interface IFollowRepository
{
    /// <summary>Створює підписку з цим статусом. Якщо вона вже є (будь-яка) — нічого не робить.</summary>
    Task Add(Guid followerId, Guid followeeId, FollowStatus status, CancellationToken ct = default);

    /// <summary>Видаляє підписку або запит. Якщо немає — нічого не робить.</summary>
    Task Remove(Guid followerId, Guid followeeId, CancellationToken ct = default);

    Task<FollowStatus?> GetStatus(Guid followerId, Guid followeeId, CancellationToken ct = default);

    /// <summary>Pending → Accepted. Повертає false, якщо такого запиту немає.</summary>
    Task<bool> AcceptRequest(Guid followerId, Guid followeeId, CancellationToken ct = default);

    /// <summary>Видаляє запит (лише Pending). Повертає false, якщо такого запиту немає.</summary>
    Task<bool> DeclineRequest(Guid followerId, Guid followeeId, CancellationToken ct = default);

    /// <summary>Приймає всі запити до користувача (коли акаунт стає публічним).</summary>
    Task AcceptAllRequests(Guid followeeId, CancellationToken ct = default);

    Task<(int Followers, int Following)> GetCounts(Guid userId, CancellationToken ct = default);

    /// <summary>Хто підписаний на користувача (з цим статусом), новіші зверху. Повертає підписників.</summary>
    Task<List<(User User, DateTime FollowedAt)>> GetFollowers(
        Guid followeeId, FollowStatus status, (DateTime Time, Guid Id)? before, int take, CancellationToken ct = default);

    /// <summary>На кого підписаний користувач (лише прийняті), новіші зверху.</summary>
    Task<List<(User User, DateTime FollowedAt)>> GetFollowing(
        Guid followerId, (DateTime Time, Guid Id)? before, int take, CancellationToken ct = default);
}
