using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Posts;
using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class PostSaveRepository : IPostSaveRepository
{
    private readonly AppDbContext _context;

    public PostSaveRepository(AppDbContext context)
    {
        _context = context;
    }

    // ON CONFLICT DO NOTHING: "перевірити, чи є, і додати" двома кроками при одночасних натисканнях
    // дало б помилку дубля ключа (500). Значення в $"..." EF передає як параметри — SQL-ін'єкції немає.
    public Task Add(Guid postId, Guid userId, CancellationToken ct = default) =>
        _context.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO post_saves (post_id, user_id, created_at)
             VALUES ({postId}, {userId}, {DateTime.UtcNow})
             ON CONFLICT (post_id, user_id) DO NOTHING
             """, ct);

    public Task Remove(Guid postId, Guid userId, CancellationToken ct = default) =>
        _context.Set<PostSave>()
            .IgnoreQueryFilters()
            .Where(s => s.PostId == postId && s.UserId == userId)
            .ExecuteDeleteAsync(ct);

    public async Task<HashSet<Guid>> GetSavedIds(
        IReadOnlyCollection<Guid> postIds, Guid userId, CancellationToken ct = default) =>
        (await _context.Set<PostSave>()
            .Where(s => s.UserId == userId && postIds.Contains(s.PostId))
            .Select(s => s.PostId)
            .ToListAsync(ct))
        .ToHashSet();
}
