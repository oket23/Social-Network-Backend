namespace SocialNetwork.Application.Comments.Responses;

public class CommentResponse
{
    public Guid Id { get; set; }

    public Guid PostId { get; set; }

    public required string Text { get; set; }

    public required CommentAuthorResponse Author { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Коментар поточного користувача — фронт показує кнопку «видалити».</summary>
    public bool IsMine { get; set; }
}

public class CommentAuthorResponse
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public string? AvatarUrl { get; set; }
}
