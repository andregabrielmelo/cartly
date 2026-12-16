using System.Globalization;
using Cartly.FunctionalTests.User;

namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthRegisterPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private static string NewEmail() => $"register-{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task CreatesTheAccountAndEmailsAConfirmationLinkButDoesNotSignIn()
    {
        var email = NewEmail();
        var session = new TestSession(factory);

        var response = await session.RegisterAsync(email);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        session.SessionCookie.ShouldBeNull();
        factory.EmailSender.Sent.ShouldContain(sent =>
            sent.To == email && sent.Subject == "Confirm your email"
        );
    }

    [Fact]
    public async Task CreatesTheAccountWhenTheConfirmationEmailFails()
    {
        var email = NewEmail();
        var session = new TestSession(factory);
        factory.EmailSender.FailWith = new InvalidOperationException("SMTP down");
        try
        {
            (await session.RegisterAsync(email)).StatusCode.ShouldBe(HttpStatusCode.Created);
        }
        finally
        {
            factory.EmailSender.FailWith = null;
        }

        // The account exists, unconfirmed: the right password is refused as unconfirmed.
        (await session.LoginAsync(email)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TheAccountCanSignInOnlyOnceItsEmailIsConfirmed()
    {
        var email = NewEmail();
        var session = new TestSession(factory);
        await session.RegisterAsync(email);

        (await session.LoginAsync(email)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var link = factory.EmailSender.LastLinkParamsTo(email);
        (
            await session.Client.PostAsync(
                "/auth/confirm-email",
                JsonContent.Create(
                    new
                    {
                        userId = int.Parse(link["userId"], CultureInfo.InvariantCulture),
                        code = link["code"],
                    }
                )
            )
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await session.LoginAsync(email)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var me = await session.Client.GetAndDeserializeAsync<UserMe.MeBody>("/users/me");
        me.Email.ShouldBe(email);
    }

    [Fact]
    public async Task SendsToTheEmailAsTypedAndSignsInWithAnyCase()
    {
        var name = $"Ada.Lovelace-{Guid.NewGuid():N}";
        var email = $"{name}@example.com";

        await new TestSession(factory).RegisterAsync($"{name}@Example.COM");

        factory.EmailSender.Sent.ShouldContain(sent => sent.To == email);
        // The right password on an unconfirmed account is a 403, so the account was found.
        (await new TestSession(factory).LoginAsync(email.ToUpperInvariant())).StatusCode.ShouldBe(
            HttpStatusCode.Forbidden
        );
    }

    [Fact]
    public async Task ReturnsConflictGivenATakenEmailInAnyCase()
    {
        var email = NewEmail();
        await new TestSession(factory).RegisterAsync(email);

        var response = await new TestSession(factory).RegisterAsync(email.ToUpperInvariant());

        // Identity's DuplicateEmail maps to UserErrors.EmailNotUnique (IdentityResultExtensions).
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("not-an-email", "long enough password")]
    [InlineData("ada@example.com", "short")]
    public async Task ReturnsBadRequestGivenInvalidInput(string email, string password)
    {
        var response = await new TestSession(factory).RegisterAsync(email, password);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ReturnsBadRequestWithTheLengthMessageGivenAOneCharacterName()
    {
        var response = await new TestSession(factory).RegisterAsync(NewEmail(), name: "A");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        ).ShouldContain("Name must be at least 2 characters");
    }
}
