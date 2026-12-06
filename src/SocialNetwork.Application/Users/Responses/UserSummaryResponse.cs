namespace SocialNetwork.Application.Users.Responses;

/// <summary>Користувач у списку: результати пошуку, підписники, підписки, запити на підписку.</summary>
public class UserSummaryResponse
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public string? AvatarUrl { get; set; }
}
