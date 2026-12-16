using Cartly.Core.ValueObjects;
using FluentValidation.Validators;

namespace Cartly.Web.Validation;

/// <summary>
/// The email rule every request uses, <c>RuleFor(x => x.Email).ValidEmailAddress()</c>: what
/// <see cref="EmailAddress.Create"/> accepts, so the endpoint's <see cref="EmailAddress.From"/>
/// never throws. Never use FluentValidation's own <c>EmailAddress()</c>, which only looks for an
/// <c>@</c>. Unlike the built-ins, it refuses null and empty values; an optional address needs a
/// <c>When</c>.
/// </summary>
public static class EmailValidatorExtensions
{
    public static IRuleBuilderOptions<T, string?> ValidEmailAddress<T>(
        this IRuleBuilder<T, string?> ruleBuilder
    ) => ruleBuilder.SetValidator(new EmailAddressValidator<T>());
}

/// <summary>
/// Derives from FluentValidation's own validator because FastEndpoints recognizes that type and
/// gives the field its <c>email</c> format in the OpenAPI document.
/// </summary>
public sealed class EmailAddressValidator<T> : AspNetCoreCompatibleEmailValidator<T>
{
    public override string Name => nameof(EmailAddressValidator<>);

    public override bool IsValid(FluentValidation.ValidationContext<T> context, string value) =>
        EmailAddress.Create(value).IsSuccess;

    protected override string GetDefaultMessageTemplate(string errorCode) =>
        EmailAddress.InvalidMessage;
}
