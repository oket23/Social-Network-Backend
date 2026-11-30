using SocialNetwork.Domain.Users;

namespace SocialNetwork.Domain.Posts;

/// <summary>
/// Вподобайка допису. Без власного Id: ключ — пара (PostId, UserId),
/// тож БД сама не дасть одному користувачу поставити дві вподобайки на допис.
/// </summary>
public class PostLike
{
    public Guid PostId { get; set; }

    public Post Post { get; set; } = null!;

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
