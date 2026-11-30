using FluentValidation;
using SocialNetwork.Application.Comments.Requests;
using SocialNetwork.Application.Comments.Responses;
using SocialNetwork.Application.Common.Abstractions;
using SocialNetwork.Application.Common.Exceptions;
using SocialNetwork.Application.Common.Responses;
using SocialNetwork.Application.Posts;
using SocialNetwork.Domain.Comments;

namespace SocialNetwork.Application.Comments;

public class CommentService : ICommentService
{
    public const int MaxTextLength = 2200;
    public const int MaxPageSize = 50;

    private const string CommentNotFoundMessage = "Коментар не знайдено.";

    private readonly ICommentRepository _commentRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IPostService _postService;
    private readonly IValidator<CreateCommentRequest> _createValidator;

    public CommentService(
        ICommentRepository commentRepository,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IPostService postService,
        IValidator<CreateCommentRequest> createValidator)
    {
        _commentRepository = commentRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _postService = postService;
        _createValidator = createValidator;
    }

    public async Task<CommentResponse> Create(Guid postId, CreateCommentRequest request, CancellationToken ct = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, ct);

        // Пост має існувати і бути видимим поточному користувачу (404/403).
        await _postService.GetById(postId, ct);

        var authorId = _currentUser.GetCurrentUserId();
        var comment = new Comment { PostId = postId, AuthorId = authorId, Text = request.Text.Trim() };

        _commentRepository.Add(comment);
        await _unitOfWork.SaveChangesAsync(ct);

        var created = await _commentRepository.GetDetails(comment.Id, ct)
            ?? throw new NotFoundException(CommentNotFoundMessage);
        return created.ToResponse(authorId);
    }

    public async Task<CursorPage<CommentResponse>> GetByPost(
        Guid postId, GetCommentsRequest request, CancellationToken ct = default)
    {
        // Пост має існувати і бути видимим поточному користувачу (404/403) — коментарі приватного
        // акаунта сторонні не бачать так само, як і самі пости.
        await _postService.GetById(postId, ct);

        var viewerId = _currentUser.GetCurrentUserId();
        var comments = await _commentRepository.GetByPost(
            postId, CommentCursor.Decode(request.Cursor), request.Limit + 1, ct);

        var hasMore = comments.Count > request.Limit;
        var items = comments.Take(request.Limit).Select(c => c.ToResponse(viewerId)).ToList();

        return new CursorPage<CommentResponse>
        {
            Items = items,
            NextCursor = hasMore ? CommentCursor.Encode(items[^1].CreatedAt, items[^1].Id) : null,
        };
    }

    public async Task Delete(Guid id, CancellationToken ct = default)
    {
        var viewerId = _currentUser.GetCurrentUserId();
        var comment = await _commentRepository.GetById(id, ct)
            ?? throw new NotFoundException(CommentNotFoundMessage);

        if (comment.AuthorId != viewerId)
        {
            throw new ForbiddenException("Видаляти можна лише власні коментарі.");
        }

        _commentRepository.Delete(comment);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
