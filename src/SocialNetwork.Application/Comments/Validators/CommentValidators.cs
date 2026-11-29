using FluentValidation;
using SocialNetwork.Application.Comments.Requests;

namespace SocialNetwork.Application.Comments.Validators;

public class CreateCommentRequestValidator : AbstractValidator<CreateCommentRequest>
{
    public CreateCommentRequestValidator()
    {
        RuleFor(x => x.Text)
            .NotEmpty().WithMessage("Коментар не може бути порожнім.")
            .MaximumLength(CommentService.MaxTextLength)
            .WithMessage($"Коментар не може бути довшим за {CommentService.MaxTextLength} символів.");
    }
}

public class GetCommentsRequestValidator : AbstractValidator<GetCommentsRequest>
{
    public GetCommentsRequestValidator()
    {
        RuleFor(x => x.Limit)
            .InclusiveBetween(1, CommentService.MaxPageSize)
            .WithMessage($"limit має бути від 1 до {CommentService.MaxPageSize}.");
    }
}
