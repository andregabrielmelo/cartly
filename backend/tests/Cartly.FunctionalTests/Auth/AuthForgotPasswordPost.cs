namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthForgotPasswordPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private Task<HttpResponseMessage> Forgot(string email) =>
        factory
            .CreateClient()
            .PostAsJsonAsync(
                "/auth/forgot-password",
                new { email },
                TestContext.Current.CancellationToken
            );

    [Fact]
    public async Task EmailsAResetLinkToAConfirmedAccount()
    {
        var user = await factory.CreateUserAsync();

        (await Forgot(user.Email.Address)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var link = factory.EmailSender.LastLinkParamsTo(user.Email.Address);
        link["email"].ShouldBe(user.Email.Address);
        link["code"].ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task AnswersTheSameWhenTheEmailCannotBeSent()
    {
        var user = await factory.CreateUserAsync();
        factory.EmailSender.FailWith = new InvalidOperationException("SMTP down");
        try
        {
            (await Forgot(user.Email.Address)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }
        finally
        {
            factory.EmailSender.FailWith = null;
        }
    }

    [Fact]
    public async Task AnswersTheSameForAnUnknownEmailAndSendsNothing()
    {
        var email = $"unknown-{Guid.NewGuid():N}@example.com";

        (await Forgot(email)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        factory.EmailSender.Sent.ShouldNotContain(sent => sent.To == email);
    }
}
