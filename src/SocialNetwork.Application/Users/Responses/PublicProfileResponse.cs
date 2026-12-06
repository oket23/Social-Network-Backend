namespace SocialNetwork.Application.Users.Responses;

/// <summary>
/// Профіль, який бачать інші користувачі. Окремий клас, а не UserProfileResponse:
/// тут навмисно немає email, телефону та інших приватних даних.
/// </summary>
public class PublicProfileResponse
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public string? Bio { get; set; }

    public string? WebsiteUrl { get; set; }

    public string? AvatarUrl { get; set; }

    /// <summary>Приватний акаунт: шапку профілю видно всім, а дописи й списки — лише власнику та підписникам.</summary>
    public bool IsPrivate { get; set; }

    /// <summary>Це профіль поточного користувача.</summary>
    public bool IsMe { get; set; }

    public int PostsCount { get; set; }

    public int FollowersCount { get; set; }

    public int FollowingCount { get; set; }

    /// <summary>Чи підписаний на нього поточний користувач: "none" / "requested" / "following" (для себе — "none").</summary>
    public FollowState FollowStatus { get; set; }
}
