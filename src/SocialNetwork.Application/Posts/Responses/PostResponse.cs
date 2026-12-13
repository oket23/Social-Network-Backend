using SocialNetwork.Domain.Posts;

namespace SocialNetwork.Application.Posts.Responses;

public class PostResponse
{
    public Guid Id { get; set; }

    public string? Caption { get; set; }

    /// <summary>Фото й відео в порядку каруселі.</summary>
    public required IReadOnlyList<PostMediaResponse> Media { get; set; }

    public required PostAuthorResponse Author { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    /// <summary>Пост поточного користувача — фронт показує кнопки «редагувати» / «видалити».</summary>
    public bool IsMine { get; set; }

    public int LikesCount { get; set; }

    /// <summary>Чи вподобав допис поточний користувач (стан сердечка).</summary>
    public bool IsLiked { get; set; }

    /// <summary>Чи зберіг допис поточний користувач (приватно, не видно іншим).</summary>
    public bool IsSaved { get; set; }
}

public class PostMediaResponse
{
    public required string Url { get; set; }

    public MediaType Type { get; set; }
}

public class PostAuthorResponse
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public string? AvatarUrl { get; set; }
}
