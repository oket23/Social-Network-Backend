using FluentValidation;
using SocialNetwork.Application.Users.Requests;

namespace SocialNetwork.Application.Users.Validators;

public class SearchUsersRequestValidator : AbstractValidator<SearchUsersRequest>
{
    public SearchUsersRequestValidator()
    {
        RuleFor(x => x.Query)
            .NotEmpty().WithMessage("Введіть нік для пошуку.")
            .MaximumLength(30).WithMessage("Нік не може бути довшим за 30 символів.");

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, PublicProfileService.MaxSearchResults)
            .WithMessage($"limit має бути від 1 до {PublicProfileService.MaxSearchResults}.");
    }
}
