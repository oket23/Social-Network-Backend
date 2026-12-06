using FluentValidation;
using SocialNetwork.Application.Users.Requests;

namespace SocialNetwork.Application.Users.Validators;

public class GetUsersRequestValidator : AbstractValidator<GetUsersRequest>
{
    public GetUsersRequestValidator()
    {
        RuleFor(x => x.Limit)
            .InclusiveBetween(1, FollowService.MaxPageSize)
            .WithMessage($"limit має бути від 1 до {FollowService.MaxPageSize}.");
    }
}
