namespace Cartly.Web.Endpoints.Users.GetById;

public sealed class GetByIdUserValidator : Validator<GetUserByIdRequest>
{
    public GetByIdUserValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id must be greater than zero");
    }
}
