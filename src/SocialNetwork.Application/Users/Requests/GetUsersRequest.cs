namespace SocialNetwork.Application.Users.Requests;

/// <summary>Параметри сторінки списку користувачів (підписники, підписки, запити): ?cursor=...&amp;limit=20.</summary>
public class GetUsersRequest
{
    /// <summary>NextCursor з попередньої сторінки; порожньо — перша сторінка.</summary>
    public string? Cursor { get; set; }

    public int Limit { get; set; } = 20;
}
