namespace SocialNetwork.Application.Posts.Responses;

/// <summary>Стан вподобайки після натискання на сердечко.</summary>
public class PostLikeResponse
{
    public Guid PostId { get; set; }

    public int LikesCount { get; set; }

    /// <summary>Чи вподобав допис поточний користувач.</summary>
    public bool IsLiked { get; set; }
}
