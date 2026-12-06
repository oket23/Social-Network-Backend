namespace SocialNetwork.Domain.Users;

/// <summary>
/// Підписка Follower → Followee. Без власного Id: ключ — пара (FollowerId, FolloweeId),
/// тож БД сама не дасть підписатися на людину двічі.
/// На публічний акаунт підписка одразу Accepted, на приватний — Pending, доки власник не прийме запит.
/// </summary>
public class Follow
{
    public Guid FollowerId { get; set; }

    public User Follower { get; set; } = null!;

    public Guid FolloweeId { get; set; }

    public User Followee { get; set; } = null!;

    public FollowStatus Status { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum FollowStatus
{
    /// <summary>Запит на підписку на приватний акаунт, ще не прийнятий.</summary>
    Pending,

    Accepted,
}
