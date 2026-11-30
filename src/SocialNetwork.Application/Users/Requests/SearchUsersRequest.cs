namespace SocialNetwork.Application.Users.Requests;

/// <summary>Параметри пошуку: ?query=ole&amp;limit=20.</summary>
public class SearchUsersRequest
{
    /// <summary>Початок ніка (без урахування регістру).</summary>
    public string? Query { get; set; }

    public int Limit { get; set; } = 20;
}
