namespace SocialNetwork.Application.Users.Responses;

/// <summary>Стан підписки поточного користувача на когось. У JSON — "none" / "requested" / "following".</summary>
public enum FollowState
{
    None,

    /// <summary>Запит на підписку на приватний акаунт надіслано, власник ще не прийняв.</summary>
    Requested,

    Following,
}

/// <summary>Відповідь після натискання «Підписатися» / «Відписатися».</summary>
public class FollowResponse
{
    public FollowState Status { get; set; }

    public int FollowersCount { get; set; }
}
