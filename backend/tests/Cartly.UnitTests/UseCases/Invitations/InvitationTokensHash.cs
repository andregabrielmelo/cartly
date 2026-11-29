using Cartly.UseCases.Invitations;

namespace Cartly.UnitTests.UseCases.Invitations;

public class InvitationTokensHash
{
    [Fact]
    public void IsTheSha256OfTheToken()
    {
        InvitationTokens
            .Hash("abc")
            .ShouldBe(
                Convert.FromHexString(
                    "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"
                )
            );
    }

    [Fact]
    public void IsTheSameForTheSameToken()
    {
        InvitationTokens.Hash("token").ShouldBe(InvitationTokens.Hash("token"));
    }
}
