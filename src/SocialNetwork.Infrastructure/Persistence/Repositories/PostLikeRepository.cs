using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Posts;
using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class PostLikeRepository : IPostLikeRepository
{
    private readonly AppDbContext _context;

    public PostLikeRepository(AppDbContext context)
    {
        _context = context;
    }

    // ON CONFLICT DO NOTHING: "перевірити, чи є, і додати" двома кроками при одночасних натисканнях
    // дало б помилку дубля ключа (500). Значення в $"..." EF передає як параметри — SQL-ін'єкції немає.
    public Task Add(Guid postId, Guid userId, CancellationToken ct = default) =>
        _context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO post_likes (post_id, user_id, created_at)
             VALUES ({postId}, {userId}, {DateTime.UtcNow})
             ON CONFLICT (post_id, user_id) DO NOTHING
             """, ct);

    public Task Remove(Guid postId, Guid userId, CancellationToken ct = default) =>
        _context.Set<PostLike>()
            .IgnoreQueryFilters()
            .Where(l => l.PostId == postId && l.UserId == userId)
            .ExecuteDeleteAsync(ct);

    public Task<Dictionary<Guid, PostLikeStats>> GetStats(
        IReadOnlyCollection<Guid> postIds, Guid viewerId, CancellationToken ct = default) =>
        _context.Set<PostLike>()
            .Where(l => postIds.Contains(l.PostId))
            .GroupBy(l => l.PostId)
            .Select(g => new
            {
                PostId = g.Key,
                LikesCount = g.Count(),
                IsLiked = g.Any(l => l.UserId == viewerId),
            })
            .ToDictionaryAsync(x => x.PostId, x => new PostLikeStats(x.LikesCount, x.IsLiked), ct);
}
