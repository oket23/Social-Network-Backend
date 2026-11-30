namespace SocialNetwork.Application.Posts;

/// <summary>Кількість вподобайок допису і чи є серед них вподобайка поточного користувача.</summary>
public record PostLikeStats(int LikesCount, bool IsLiked)
{
    public static readonly PostLikeStats None = new(0, false);
}
