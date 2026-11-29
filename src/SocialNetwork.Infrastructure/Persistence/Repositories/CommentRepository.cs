using Microsoft.EntityFrameworkCore;
using SocialNetwork.Application.Comments;
using SocialNetwork.Domain.Comments;
using SocialNetwork.Infrastructure.Persistence.Repositories.Base;

namespace SocialNetwork.Infrastructure.Persistence.Repositories;

public class CommentRepository : RepositoryBase<Comment>, ICommentRepository
{
    public CommentRepository(AppDbContext context) : base(context)
    {
    }

    public Task<Comment?> GetDetails(Guid id, CancellationToken ct = default) =>
        WithAuthor(Query).FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<List<Comment>> GetByPost(
        Guid postId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default)
    {
        var comments = Query.Where(c => c.PostId == postId);

        if (before is { } cursor)
        {
            // Лише CreatedAt < before губив би коментарі з однаковим часом — додаємо Id як "тай-брейкер".
            comments = comments.Where(c => c.CreatedAt < cursor.CreatedAt
                || (c.CreatedAt == cursor.CreatedAt && c.Id < cursor.Id));
        }

        return WithAuthor(comments)
            .OrderByDescending(c => c.CreatedAt)
            .ThenByDescending(c => c.Id)
            .Take(take)
            .ToListAsync(ct);
    }

    private static IQueryable<Comment> WithAuthor(IQueryable<Comment> comments) =>
        comments.Include(c => c.Author);
}
