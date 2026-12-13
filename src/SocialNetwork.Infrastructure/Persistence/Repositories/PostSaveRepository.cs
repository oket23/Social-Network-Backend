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

    public async Task<List<Post>> GetSavedPosts(
        Guid userId, (DateTime SavedAt, Guid PostId)? before, int take, CancellationToken ct = default)
    {
        var saves = _context.Set<PostSave>().Where(s => s.UserId == userId);
        if (before is { } cursor)
        {
            // Лише CreatedAt < before губив би записи з таким самим часом — додаємо PostId як "тай-брейкер".
            saves = saves.Where(s => s.CreatedAt < cursor.SavedAt
                || (s.CreatedAt == cursor.SavedAt && s.PostId < cursor.PostId));
        }

        var orderedIds = await saves
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.PostId)
            .Take(take)
            .Select(s => s.PostId)
            .ToListAsync(ct);

        var posts = await _context.Set<Post>()
            .Where(p => orderedIds.Contains(p.Id))
            .Include(p => p.Author)
            .Include(p => p.Media)
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Id, ct);

        // Порядок за часом збереження, не за порядком вибірки постів із БД.
        return orderedIds.Select(id => posts[id]).ToList();
    }
}
