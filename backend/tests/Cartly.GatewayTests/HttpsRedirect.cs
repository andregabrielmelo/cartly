namespace Cartly.GatewayTests;

/// <summary>Plain HTTP is redirected to HTTPS, except Let's Encrypt's challenges.</summary>
public class HttpsRedirect(GatewayFixture gateway)
{
    [Fact]
    public async Task RedirectsPlainHttpToHttps()
    {
        var response = await gateway
            .CreateClient("http")
            .GetAsync("/lists/abc?x=1", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.PermanentRedirect);
        response.Headers.Location.ShouldBe(new Uri($"https://{GatewayFixture.Host}/lists/abc?x=1"));
        response.Headers.Contains("Strict-Transport-Security").ShouldBeFalse();
    }

    [Fact]
    public async Task AnswersAcmeChallengesOverHttp()
    {
        var response = await gateway
            .CreateClient("http")
            .GetAsync(
                $"/.well-known/acme-challenge/{GatewayFixture.AcmeToken}",
                TestContext.Current.CancellationToken
            );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldBe(GatewayFixture.AcmeToken + ".thumbprint");
    }
}
