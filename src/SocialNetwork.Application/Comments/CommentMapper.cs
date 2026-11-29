using SocialNetwork.Application.Comments.Responses;
using SocialNetwork.Domain.Comments;

namespace SocialNetwork.Application.Comments;

public static class CommentMapper
{
    /// <summary>Коментар має бути завантажений разом з Author.</summary>
    public static CommentResponse ToResponse(this Comment comment, Guid viewerId) => new()
    {
        Id = comment.Id,
        PostId = comment.PostId,
        Text = comment.Text,
        Author = new CommentAuthorResponse
        {
            Id = comment.Author.Id,
            Username = comment.Author.UserName!,
            DisplayName = comment.Author.DisplayName,
            AvatarUrl = comment.Author.AvatarUrl,
        },
        CreatedAt = comment.CreatedAt,
        IsMine = comment.AuthorId == viewerId,
    };
}
