using SocialNetwork.Application.Comments.Requests;
using SocialNetwork.Application.Comments.Responses;
using SocialNetwork.Application.Common.Responses;

namespace SocialNetwork.Application.Comments;

public interface ICommentService
{
    /// <summary>Пост має існувати і бути видимим поточному користувачу, інакше 404/403.</summary>
    Task<CommentResponse> Create(Guid postId, CreateCommentRequest request, CancellationToken ct = default);

    Task<CursorPage<CommentResponse>> GetByPost(
        Guid postId, GetCommentsRequest request, CancellationToken ct = default);

    /// <summary>Видаляє коментар. Лише автор, інакше 403.</summary>
    Task Delete(Guid id, CancellationToken ct = default);
}
