using Cartly.Infrastructure.Email;
using MailKit.Security;

namespace Cartly.IntegrationTests.Email;

/// <summary>A password only ever travels over TLS; without a login, MailKit picks.</summary>
public class MimeKitEmailSenderSocketOptionsFor
{
    [Fact]
    public void LetsMailKitPickWithoutALogin()
    {
        MimeKitEmailSender
            .SocketOptionsFor(new MailserverConfiguration { Port = 1025 })
            .ShouldBe(SecureSocketOptions.Auto);
    }

    [Fact]
    public void UsesTlsFromTheFirstByteOnPort465WithALogin()
    {
        MimeKitEmailSender
            .SocketOptionsFor(WithLogin(465))
            .ShouldBe(SecureSocketOptions.SslOnConnect);
    }

    [Theory]
    [InlineData(587)]
    [InlineData(2587)]
    public void RequiresStartTlsOnOtherPortsWithALogin(int port)
    {
        MimeKitEmailSender.SocketOptionsFor(WithLogin(port)).ShouldBe(SecureSocketOptions.StartTls);
    }

    private static MailserverConfiguration WithLogin(int port) =>
        new()
        {
            Hostname = "smtp.example.test",
            Port = port,
            Username = "resend",
            Password = "re_test",
        };
}
