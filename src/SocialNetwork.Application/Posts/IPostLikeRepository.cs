namespace SocialNetwork.Application.Posts;

/// <summary>
/// Не IRepository: додавання і зняття — одразу один атомарний SQL-запит (без UnitOfWork),
/// щоб два одночасні натискання не конфліктували між собою.
/// </summary>
public interface IPostLikeRepository
{
    /// <summary>Ставить вподобайку. Якщо вона вже є — нічого не робить.</summary>
    Task Add(Guid postId, Guid userId, CancellationToken ct = default);

    /// <summary>Знімає вподобайку. Якщо її немає — нічого не робить.</summary>
    Task Remove(Guid postId, Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Лічильники й стан для кількох дописів одним запитом (щоб стрічка не робила запит на кожен допис).
    /// Дописів без вподобайок у словнику немає.
    /// </summary>
    Task<Dictionary<Guid, PostLikeStats>> GetStats(
        IReadOnlyCollection<Guid> postIds, Guid viewerId, CancellationToken ct = default);
}
