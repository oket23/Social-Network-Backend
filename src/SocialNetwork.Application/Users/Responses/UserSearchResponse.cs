namespace SocialNetwork.Application.Users.Responses;

/// <summary>Рядок у списку результатів пошуку.</summary>
public class UserSearchResponse
{
    public Guid Id { get; set; }

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    public string? AvatarUrl { get; set; }
}
