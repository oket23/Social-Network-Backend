namespace SocialNetwork.Application.Posts.Responses;

/// <summary>Стан збереження допису після додавання/зняття.</summary>
public class PostSaveResponse
{
    public Guid PostId { get; set; }

    public bool IsSaved { get; set; }
}
