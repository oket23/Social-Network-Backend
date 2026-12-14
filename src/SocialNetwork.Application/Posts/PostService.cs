using FluentValidation;
using Microsoft.AspNetCore.Identity;
using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Common.Exceptions;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts.Requests;
using SocialNetwork.Application.Posts.Responses;
using SocialNetwork.Application.Storage;
using SocialNetwork.Application.Users;
using SocialNetwork.Domain.Posts;
using SocialNetwork.Domain.Users;

namespace SocialNetwork.Application.Posts;

public class PostService : IPostService
{
    public const int MaxMediaCount = 10;
    public const int MaxCaptionLength = 2200;
    public const int MaxPageSize = 50;

    private const string PostNotFoundMessage = "Пост не знайдено.";
    private const string PrivateAccountMessage = "Це приватний акаунт.";

    private readonly IPostRepository _postRepository;
    private readonly IPostLikeRepository _postLikeRepository;
    private readonly IPostSaveRepository _postSaveRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IFileStorage _fileStorage;
    private readonly IFileCleanupService _fileCleanup;
    private readonly UserManager<User> _userManager;
    private readonly IFollowService _followService;
    private readonly IValidator<CreatePostRequest> _createValidator;

    public PostService(
        IPostRepository postRepository,
        IPostLikeRepository postLikeRepository,
        IPostSaveRepository postSaveRepository,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IFileStorage fileStorage,
        IFileCleanupService fileCleanup,
        UserManager<User> userManager,
        IFollowService followService,
        IValidator<CreatePostRequest> createValidator)
    {
        _postRepository = postRepository;
        _postLikeRepository = postLikeRepository;
        _postSaveRepository = postSaveRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _fileStorage = fileStorage;
        _fileCleanup = fileCleanup;
        _userManager = userManager;
        _followService = followService;
        _createValidator = createValidator;
    }

    public async Task<PostResponse> Create(CreatePostRequest request, CancellationToken ct = default)
    {
        // Запит з файлами збирає контролер, тож ValidationFilter його не бачить — валідуємо тут.
        await _createValidator.ValidateAndThrowAsync(request, ct);

        // Спершу перевіряємо всі файли, щоб не завантажити половину і впасти на сьомому.
        var mediaInfo = request.Files
            .Select(f => PostMediaFiles.GetMediaOrThrow(f.ContentType, f.Length))
            .ToList();

        var authorId = _currentUser.GetCurrentUserId();
        var post = new Post { AuthorId = authorId, Caption = NormalizeCaption(request.Caption) };
        var uploadedUrls = new List<string>();

        try
        {
            for (var i = 0; i < request.Files.Count; i++)
            {
                var file = request.Files[i];
                var (type, extension) = mediaInfo[i];
                var path = $"posts/{authorId}/{Guid.NewGuid():N}{extension}";
                var url = await _fileStorage.UploadAsync(file.Content, path, file.ContentType, ct);

                uploadedUrls.Add(url);
                post.Media.Add(new PostMedia { Url = url, Position = i, Type = type });
            }

            _postRepository.Add(post);
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch
        {
            // Пост не створився — завантажені файли нікому не потрібні, прибираємо їх зі сховища.
            // Спершу відкидаємо незбережений пост: якщо видалення файлу впаде, черга повторних спроб
            // робить SaveChanges — і без цього разом із рядком черги записала б і "невдалий" пост.
            _unitOfWork.DiscardChanges();
            foreach (var url in uploadedUrls)
            {
                await _fileCleanup.TryDeleteOrEnqueue(url);
            }

            throw;
        }

        return await GetVisiblePost(post.Id, authorId, ct);
    }

    public Task<PostResponse> GetById(Guid id, CancellationToken ct = default) =>
        GetVisiblePost(id, _currentUser.GetCurrentUserId(), ct);

    public async Task<PostResponse> Update(Guid id, UpdatePostRequest request, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var post = await GetOwnPost(id, viewerId, ct);

        post.Caption = NormalizeCaption(request.Caption);
        post.UpdatedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return await GetVisiblePost(id, viewerId, ct);
    }

    public async Task Delete(Guid id, CancellationToken ct = default)
    {
        var post = await GetOwnPost(id, _currentUser.GetCurrentUserId(), ct);

        // Soft delete: запис лишається в БД з DeletedAt і зникає з усіх запитів (query filter).
        _postRepository.Delete(post);
        await _unitOfWork.SaveChangesAsync(ct);

        // А фото видаляємо по-справжньому: інакше вони відкривалися б за прямим посиланням.
        // Пост у БД уже змінено — збій видалення файлу не має ламати запит і не зупиняє видалення решти.
        foreach (var media in post.Media)
        {
            await _fileCleanup.TryDeleteOrEnqueue(media.Url);
        }
    }

    public async Task<CursorPage<PostResponse>> GetFeed(GetPostsRequest request, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var posts = await _postRepository.GetFeed(viewerId, PostCursor.Decode(request.Cursor), request.Limit + 1, ct);
        return await ToPage(posts, request.Limit, viewerId, ct);
    }

    public async Task<CursorPage<PostResponse>> GetReels(GetPostsRequest request, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var posts = await _postRepository.GetReels(viewerId, PostCursor.Decode(request.Cursor), request.Limit + 1, ct);
        return await ToPage(posts, request.Limit, viewerId, ct);
    }

    public async Task<CursorPage<PostResponse>> GetUserPosts(
        string username, GetPostsRequest request, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var author = await _userManager.FindByNameAsync(username)
            ?? throw new NotFoundException("Користувача не знайдено.");

        if (!await _followService.CanSeeContent(author, viewerId, ct))
        {
            throw new ForbiddenException(PrivateAccountMessage);
        }

        var before = PostCursor.Decode(request.Cursor);
        var posts = await _postRepository.GetByAuthor(author.Id, before, request.Limit + 1, ct);
        return await ToPage(posts, request.Limit, viewerId, ct);
    }

    public async Task<PostLikeResponse> Like(Guid id, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        await EnsureVisible(id, viewerId, ct);

        await _postLikeRepository.Add(id, viewerId, ct);
        return await GetLikeState(id, viewerId, ct);
    }

    public async Task<PostLikeResponse> Unlike(Guid id, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        await EnsureVisible(id, viewerId, ct);

        await _postLikeRepository.Remove(id, viewerId, ct);
        return await GetLikeState(id, viewerId, ct);
    }

    public async Task<PostSaveResponse> Save(Guid id, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        await EnsureVisible(id, viewerId, ct);

        await _postSaveRepository.Add(id, viewerId, ct);
        return new PostSaveResponse { PostId = id, IsSaved = true };
    }

    public async Task<PostSaveResponse> Unsave(Guid id, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        await EnsureVisible(id, viewerId, ct);

        await _postSaveRepository.Remove(id, viewerId, ct);
        return new PostSaveResponse { PostId = id, IsSaved = false };
    }

    public async Task<CursorPage<PostResponse>> GetSavedPosts(GetPostsRequest request, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var saved = await _postRepository.GetSaved(viewerId, PostCursor.Decode(request.Cursor), request.Limit + 1, ct);
        var savedAt = saved.ToDictionary(s => s.Post.Id, s => s.SavedAt);

        // Курсор — час збереження, а не створення допису: саме за ним відсортований список.
        return await ToPage(saved.Select(s => s.Post).ToList(), request.Limit, viewerId, ct,
            last => PostCursor.Encode(savedAt[last.Id], last.Id));
    }

    private async Task<PostResponse> GetVisiblePost(Guid id, Guid viewerId, CancellationToken ct)
    {
        var post = await EnsureVisible(id, viewerId, ct);
        var isSaved = await _postSaveRepository.GetSavedIds([id], viewerId, ct);
        return post.ToResponse(viewerId, await GetLikeStats(id, viewerId, ct), isSaved.Contains(id));
    }

    /// <summary>Допис існує (інакше 404) і видимий поточному користувачу (інакше 403).</summary>
    private async Task<Post> EnsureVisible(Guid id, Guid viewerId, CancellationToken ct)
    {
        var post = await _postRepository.GetDetails(id, ct)
            ?? throw new NotFoundException(PostNotFoundMessage);

        if (!await _followService.CanSeeContent(post.Author, viewerId, ct))
        {
            throw new ForbiddenException(PrivateAccountMessage);
        }

        return post;
    }

    private async Task<PostLikeStats> GetLikeStats(Guid postId, Guid viewerId, CancellationToken ct)
    {
        var stats = await _postLikeRepository.GetStats([postId], viewerId, ct);
        return stats.GetValueOrDefault(postId, PostLikeStats.None);
    }

    private async Task<PostLikeResponse> GetLikeState(Guid postId, Guid viewerId, CancellationToken ct)
    {
        var stats = await GetLikeStats(postId, viewerId, ct);
        return new PostLikeResponse { PostId = postId, LikesCount = stats.LikesCount, IsLiked = stats.IsLiked };
    }

    /// <summary>Пост для зміни/видалення: існує і належить поточному користувачу.</summary>
    private async Task<Post> GetOwnPost(Guid id, Guid viewerId, CancellationToken ct)
    {
        var post = await _postRepository.GetWithMedia(id, ct)
            ?? throw new NotFoundException(PostNotFoundMessage);

        if (post.AuthorId != viewerId)
        {
            throw new ForbiddenException("Змінювати й видаляти можна лише власні пости.");
        }

        return post;
    }

    public Task<int> CountByAuthor(Guid authorId, CancellationToken ct = default) =>
        _postRepository.CountByAuthor(authorId, ct);

    /// <summary>
    /// Репозиторій повертає limit + 1 пост: якщо "зайвий" є — існує наступна сторінка.
    /// encodeCursor — як закодувати курсор з останнього поста сторінки; за замовчуванням — час створення + Id.
    /// </summary>
    private async Task<CursorPage<PostResponse>> ToPage(
        List<Post> posts, int limit, Guid viewerId, CancellationToken ct, Func<PostResponse, string>? encodeCursor = null)
    {
        var hasMore = posts.Count > limit;
        var pagePosts = posts.Take(limit).ToList();
        var postIds = pagePosts.Select(p => p.Id).ToList();
        var likes = await _postLikeRepository.GetStats(postIds, viewerId, ct);
        var savedIds = await _postSaveRepository.GetSavedIds(postIds, viewerId, ct);
        var items = pagePosts
            .Select(p => p.ToResponse(viewerId, likes.GetValueOrDefault(p.Id, PostLikeStats.None), savedIds.Contains(p.Id)))
            .ToList();

        return new CursorPage<PostResponse>
        {
            Items = items,
            NextCursor = hasMore
                ? encodeCursor?.Invoke(items[^1]) ?? PostCursor.Encode(items[^1].CreatedAt, items[^1].Id)
                : null,
        };
    }

    private static string? NormalizeCaption(string? caption) =>
        string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
}
