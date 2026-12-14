using SocialNetwork.Domain.Users;

namespace SocialNetwork.Domain.Posts;

/// <summary>
/// Збережений допис. Без власного Id: ключ — пара (PostId, UserId),
/// тож БД сама не дасть одному користувачу зберегти один допис двічі.
/// </summary>
public class PostSave
{
    public Guid PostId { get; set; }

    public Post Post { get; set; } = null!;

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
