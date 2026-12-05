using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Web.Validation;

namespace Cartly.Web.Endpoints.Users.UpdateUser;

public sealed class UpdateUserValidator : Validator<UpdateUserRequest>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Name is required")
            .MinimumLength(2)
            .WithMessage("Name must be at least 2 characters")
            .MaximumLength(UserName.MaxLength)
            .WithMessage($"User name must not exceed {UserName.MaxLength} characters");
        // Id comes from the route (route values override the body), so there is no separate
        // body Id to compare it against.
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id must be greater than zero");
        RuleFor(x => x.PhoneCountryCode).PhoneCountryCode();
        RuleFor(x => x.PhoneNumber).PhoneNumber();
        RuleFor(x => x.PhoneExtension).PhoneExtension();
    }
}
