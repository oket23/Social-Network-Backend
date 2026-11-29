using SocialNetwork.Domain.Common;
using SocialNetwork.Domain.Posts;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Domain.Comments;

/// <summary>Коментар під дописом. Фізично видаляється (без м'якого видалення).</summary>
public class Comment : BaseEntity
{
    public Guid PostId { get; set; }

    public Post Post { get; set; } = null!;

    public Guid AuthorId { get; set; }

    public User Author { get; set; } = null!;

    public required string Text { get; set; }
}
