using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Posts;
using SocialNetwork.Domain.Posts;
using SocialNetwork.Domain.Users;
using SocialNetwork.Infrastructure.Persistence.Repositories.Base;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class PostRepository : RepositoryBase<Post>, IPostRepository
{
    public PostRepository(AppDbContext context) : base(context)
    {
    }

    public Task<Post?> GetWithMedia(Guid id, CancellationToken ct = default) =>
        Set.Include(p => p.Media).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<Post?> GetDetails(Guid id, CancellationToken ct = default) =>
        WithDetails(Query).FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<Post>> GetFeed(
        Guid viewerId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default) =>
        Page(VisibleTo(viewerId), before, take, ct);

    public Task<List<Post>> GetReels(
        Guid viewerId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default) =>
        Page(VisibleTo(viewerId).Where(p => p.Media.Any(m => m.Type == MediaType.Video)), before, take, ct);

    public Task<List<Post>> GetByAuthor(
        Guid authorId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default) =>
        Page(Query.Where(p => p.AuthorId == authorId), before, take, ct);

    public Task<int> CountByAuthor(Guid authorId, CancellationToken ct = default) =>
        Query.CountAsync(p => p.AuthorId == authorId, ct);

    public async Task<List<(Post Post, DateTime SavedAt)>> GetSaved(
        Guid userId, (DateTime SavedAt, Guid PostId)? before, int take, CancellationToken ct = default)
    {
        // Лише ті збережені, які користувач досі може бачити: якщо автор закрив акаунт чи користувач
        // відписався від приватного — допис зникає зі "Збереженого" так само, як зі стрічки (GET /posts/{id} → 403).
        var visible = VisibleTo(userId);
        var saves = _context.Set<PostSave>().AsNoTracking()
            .Where(s => s.UserId == userId && visible.Any(p => p.Id == s.PostId));

        if (before is { } cursor)
        {
            // Курсор — час збереження + Id допису (сортуємо саме за ними, а не за часом створення допису).
            saves = saves.Where(s => s.CreatedAt < cursor.SavedAt
                || (s.CreatedAt == cursor.SavedAt && s.PostId < cursor.PostId));
        }

        var page = await saves
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.PostId)
            .Take(take)
            .Select(s => new { s.PostId, s.CreatedAt })
            .ToListAsync(ct);

        var ids = page.Select(s => s.PostId).ToList();
        var posts = await WithDetails(Query.Where(p => ids.Contains(p.Id)))
            .AsSplitQuery()
            .ToDictionaryAsync(p => p.Id, ct);

        // Порядок — за часом збереження. Допис, видалений між двома запитами, просто пропускаємо.
        return page
            .Where(s => posts.ContainsKey(s.PostId))
            .Select(s => (posts[s.PostId], s.CreatedAt))
            .ToList();
    }

    /// <summary>
    /// Дописи, які бачить viewer: публічних акаунтів, власні та приватних, на які він підписаний (Accepted).
    /// Те саме правило, що й IFollowService.CanSeeContent, але одним SQL-запитом для всієї стрічки:
    /// таблицю follows читаємо тут напряму — це лише JOIN для читання, перевагу моноліту.
    /// </summary>
    private IQueryable<Post> VisibleTo(Guid viewerId) =>
        Query.Where(p => !p.Author.IsPrivate
            || p.AuthorId == viewerId
            || _context.Set<Follow>().Any(f =>
                f.FollowerId == viewerId && f.FolloweeId == p.AuthorId && f.Status == FollowStatus.Accepted));

    private static Task<List<Post>> Page(
        IQueryable<Post> posts, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct)
    {
        if (before is { } cursor)
        {
            // Лише CreatedAt < before губив би пости з таким самим часом — додаємо Id як "тай-брейкер".
            posts = posts.Where(p => p.CreatedAt < cursor.CreatedAt
                || (p.CreatedAt == cursor.CreatedAt && p.Id < cursor.Id));
        }

        return WithDetails(posts)
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Take(take)
            // Окремий SQL-запит для фото: без нього JOIN множив би рядки постів на кількість фото.
            .AsSplitQuery()
            .ToListAsync(ct);
    }

    private static IQueryable<Post> WithDetails(IQueryable<Post> posts) =>
        posts.Include(p => p.Author).Include(p => p.Media);
}
