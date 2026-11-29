using System.Buffers.Text;
using Cartly.UseCases.Invitations;

namespace Cartly.UnitTests.UseCases.Invitations;

public class InvitationTokensNew
{
    [Fact]
    public void MakesA32ByteBase64UrlToken()
    {
        var (token, _) = InvitationTokens.New();

        Base64Url.DecodeFromChars(token).Length.ShouldBe(InvitationTokens.TokenBytes);
        token.ShouldNotContain('+');
        token.ShouldNotContain('/');
        token.ShouldNotContain('=');
    }

    [Fact]
    public void ReturnsTheTokensHashNotTheToken()
    {
        var (token, hash) = InvitationTokens.New();

        hash.ShouldBe(InvitationTokens.Hash(token));
        hash.ShouldNotBe(System.Text.Encoding.UTF8.GetBytes(token));
    }

    [Fact]
    public void MakesADifferentTokenEachTime()
    {
        InvitationTokens.New().Token.ShouldNotBe(InvitationTokens.New().Token);
    }
}
