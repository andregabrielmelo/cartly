namespace Cartly.UnitTests.Core.UserAggregate;

public class UserUpdateName
{
    [Fact]
    public void ChangesTheName()
    {
        var user = TestUsers.Saved();
        var newName = UserName.From("Grace Hopper");

        user.UpdateName(newName);

        user.Name.ShouldBe(newName);
    }
}
