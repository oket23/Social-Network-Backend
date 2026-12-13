using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Requests;
using SocialNetwork.Application.Posts.Responses;

namespace SocialNetwork.Application.Posts;

public interface IPostService
{
    Task<PostResponse> Create(CreatePostRequest request, CancellationToken ct = default);

    Task<PostResponse> GetById(Guid id, CancellationToken ct = default);

    /// <summary>Змінює підпис. Лише автор, інакше 403.</summary>
    Task<PostResponse> Update(Guid id, UpdatePostRequest request, CancellationToken ct = default);

    /// <summary>Видаляє пост і його фото зі сховища. Лише автор, інакше 403.</summary>
    Task Delete(Guid id, CancellationToken ct = default);

    /// <summary>Ставить вподобайку; повторний виклик нічого не змінює. Допис має бути видимим, інакше 404/403.</summary>
    Task<PostLikeResponse> Like(Guid id, CancellationToken ct = default);

    /// <summary>Знімає вподобайку; повторний виклик нічого не змінює. Допис має бути видимим, інакше 404/403.</summary>
    Task<PostLikeResponse> Unlike(Guid id, CancellationToken ct = default);

    /// <summary>Зберігає допис; повторний виклик нічого не змінює. Допис має бути видимим, інакше 404/403.</summary>
    Task<PostSaveResponse> Save(Guid id, CancellationToken ct = default);

    /// <summary>Знімає зі збережених; повторний виклик нічого не змінює. Допис має бути видимим, інакше 404/403.</summary>
    Task<PostSaveResponse> Unsave(Guid id, CancellationToken ct = default);

    /// <summary>Збережені дописи поточного користувача, новіші (за часом збереження) зверху.</summary>
    Task<CursorPage<PostResponse>> GetSavedPosts(GetPostsRequest request, CancellationToken ct = default);

    /// <summary>
    /// Стрічка, новіші зверху: пости всіх публічних акаунтів, власні та приватних акаунтів,
    /// на які поточний користувач підписаний.
    /// </summary>
    Task<CursorPage<PostResponse>> GetFeed(GetPostsRequest request, CancellationToken ct = default);

    /// <summary>Reels: як стрічка (ті самі правила видимості), але лише дописи, де є хоча б одне відео.</summary>
    Task<CursorPage<PostResponse>> GetReels(GetPostsRequest request, CancellationToken ct = default);

    /// <summary>Пости користувача (сітка в профілі). Приватний акаунт — лише власнику та підписникам.</summary>
    Task<CursorPage<PostResponse>> GetUserPosts(string username, GetPostsRequest request, CancellationToken ct = default);

    /// <summary>Кількість дописів користувача (для шапки профілю).</summary>
    Task<int> CountByAuthor(Guid authorId, CancellationToken ct = default);
}
