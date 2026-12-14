using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Application.Posts;

public interface IPostRepository : IRepository<Post>
{
    /// <summary>Для змін (з трекінгом), разом з фото.</summary>
    Task<Post?> GetWithMedia(Guid id, CancellationToken ct = default);

    /// <summary>Для показу (без трекінгу): з автором і фото.</summary>
    Task<Post?> GetDetails(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Стрічка: пости публічних акаунтів, власні та приватних акаунтів, на які viewer підписаний.
    /// Новіші за <paramref name="before"/> не беруться.
    /// </summary>
    Task<List<Post>> GetFeed(
        Guid viewerId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default);

    /// <summary>Як GetFeed, але лише пости, де є хоча б одне відео.</summary>
    Task<List<Post>> GetReels(
        Guid viewerId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default);

    Task<List<Post>> GetByAuthor(
        Guid authorId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default);

    Task<int> CountByAuthor(Guid authorId, CancellationToken ct = default);

    /// <summary>
    /// Збережені користувачем дописи, які він досі може бачити, новіші (за часом збереження) зверху.
    /// Збережені раніше за <paramref name="before"/> (час збереження + Id допису) не беруться.
    /// </summary>
    Task<List<(Post Post, DateTime SavedAt)>> GetSaved(
        Guid userId, (DateTime SavedAt, Guid PostId)? before, int take, CancellationToken ct = default);
}
