using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Domain.Comments;

namespace SocialNetwork.Application.Comments;

public interface ICommentRepository : IRepository<Comment>
{
    /// <summary>Для показу (без трекінгу): з автором.</summary>
    Task<Comment?> GetDetails(Guid id, CancellationToken ct = default);

    /// <summary>Коментарі допису, новіші зверху.</summary>
    Task<List<Comment>> GetByPost(
        Guid postId, (DateTime CreatedAt, Guid Id)? before, int take, CancellationToken ct = default);
}
