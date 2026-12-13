using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Application.Posts;

/// <summary>
/// Не IRepository: додавання і зняття — одразу один атомарний SQL-запит (без UnitOfWork),
/// щоб два одночасні натискання не конфліктували між собою. Аналог IPostLikeRepository.
/// </summary>
public interface IPostSaveRepository
{
    /// <summary>Зберігає допис. Якщо вже збережений — нічого не робить.</summary>
    Task Add(Guid postId, Guid userId, CancellationToken ct = default);

    /// <summary>Знімає зі збережених. Якщо не було збережено — нічого не робить.</summary>
    Task Remove(Guid postId, Guid userId, CancellationToken ct = default);

    /// <summary>Які з переданих дописів збережені поточним користувачем (для стрічки/профілю одним запитом).</summary>
    Task<HashSet<Guid>> GetSavedIds(IReadOnlyCollection<Guid> postIds, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Збережені дописи користувача, новіші (за часом збереження) зверху.
    /// Новіші за <paramref name="before"/> (час збереження + Id) не беруться.
    /// </summary>
    Task<List<Post>> GetSavedPosts(
        Guid userId, (DateTime SavedAt, Guid PostId)? before, int take, CancellationToken ct = default);
}
