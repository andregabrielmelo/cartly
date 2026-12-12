using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Users;

namespace Cartly.IntegrationTests.Identity;

public class IdentityServiceCreateUser(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private const string Password = "correct horse battery staple";

    private IIdentityService Identity => Services.GetRequiredService<IIdentityService>();

    [Fact]
    public async Task CreatesTheProfileAndAnUnconfirmedAccountWithNoRoles()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail();

        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            email,
            Password,
            cancellationToken
        );

        var account = await Identity.GetUserAsync(created.ShouldSucceed(), cancellationToken);
        account.ShouldNotBeNull();
        account.Email.ShouldBe(email);
        account.EmailConfirmed.ShouldBeFalse();
        account.Roles.ShouldBeEmpty();
        (
            await GetRepository<User>().GetByIdAsync(created.ShouldSucceed(), cancellationToken)
        )!.Name.ShouldBe(UserName.From("Ada"));
    }

    [Fact]
    public async Task FailsForATakenEmailAndLeavesNoProfileBehind()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail();
        await Identity.CreateUserAsync(UserName.From("Ada"), email, Password, cancellationToken);
        var profiles = await DbContext.UserProfiles.CountAsync(cancellationToken);

        using var scope = NewScope();
        var second = await scope
            .ServiceProvider.GetRequiredService<IIdentityService>()
            .CreateUserAsync(UserName.From("Grace"), email, Password, cancellationToken);

        second.ShouldFailWith(ErrorType.Conflict);
        (await DbContext.UserProfiles.CountAsync(cancellationToken)).ShouldBe(profiles);
    }

    [Fact]
    public async Task FailsForAShortPasswordAndLeavesNoProfileBehind()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var profiles = await DbContext.UserProfiles.CountAsync(cancellationToken);

        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            NewEmail(),
            "short",
            cancellationToken
        );

        created.ShouldFail().Code.ShouldBe(ErrorCodes.AccountPasswordRejected);
        (await DbContext.UserProfiles.CountAsync(cancellationToken)).ShouldBe(profiles);
    }

    [Fact]
    public async Task OfTwoConcurrentRegistrationsWithOneEmailOnlyOneSucceeds()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var email = NewEmail();
        using var first = NewScope();
        using var second = NewScope();

        var results = await Task.WhenAll(
            first
                .ServiceProvider.GetRequiredService<IIdentityService>()
                .CreateUserAsync(UserName.From("Ada"), email, Password, cancellationToken),
            second
                .ServiceProvider.GetRequiredService<IIdentityService>()
                .CreateUserAsync(UserName.From("Ada"), email, Password, cancellationToken)
        );

        results.Count(result => result.Value is UserId).ShouldBe(1);
        // Identity's own check, or the unique index when both passed it at once.
        results.Single(result => result.Value is Error).ShouldFailWith(UserErrors.EmailNotUnique);
        // Identity stores the email upper-cased (UserManager.NormalizeEmail).
        var normalizedEmail = email.Value.ToUpperInvariant();
        (
            await DbContext.Users.CountAsync(
                account => account.NormalizedEmail == normalizedEmail,
                cancellationToken
            )
        ).ShouldBe(1);
    }

    [Fact]
    public async Task DeletingTheProfileDeletesTheAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            NewEmail(),
            Password,
            cancellationToken
        );
        var userId = created.ShouldSucceed();
        var profile = await GetRepository<User>().GetByIdAsync(userId, cancellationToken);

        await GetRepository<User>().DeleteAsync(profile!, cancellationToken);

        using var scope = NewScope();
        (
            await scope
                .ServiceProvider.GetRequiredService<IIdentityService>()
                .GetUserAsync(userId, cancellationToken)
        ).ShouldBeNull();
    }

    [Fact]
    public async Task AddToRolesAddsEveryRole()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = await CreateAsync(cancellationToken);

        var added = await Identity.AddToRolesAsync(
            id,
            [Role.Member, Role.Admin],
            cancellationToken
        );

        added.ShouldSucceed();
        (await Identity.GetUserAsync(id, cancellationToken))!.Roles.ShouldBe(
            [Role.Admin.Name, Role.Member.Name],
            ignoreOrder: true
        );
    }

    [Fact]
    public async Task AddToRolesSkipsTheRolesTheAccountHas()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = await CreateAsync(cancellationToken);
        await Identity.AddToRolesAsync(id, [Role.Member], cancellationToken);

        var added = await Identity.AddToRolesAsync(
            id,
            [Role.Member, Role.Admin],
            cancellationToken
        );

        added.ShouldSucceed();
        (await Identity.GetUserAsync(id, cancellationToken))!.Roles.ShouldBe(
            [Role.Admin.Name, Role.Member.Name],
            ignoreOrder: true
        );
    }

    [Fact]
    public async Task AddToRolesRefusesARoleListedTwiceAndChangesNothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = await CreateAsync(cancellationToken);

        var added = await Identity.AddToRolesAsync(
            id,
            [Role.Member, Role.Admin, Role.Admin],
            cancellationToken
        );

        added.ShouldFailWith(ErrorType.Unexpected);
        (await Identity.GetUserAsync(id, cancellationToken))!.Roles.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddToRolesIsNotFoundForAnUnknownUser()
    {
        var added = await Identity.AddToRolesAsync(
            UserId.From(int.MaxValue),
            [Role.Member],
            TestContext.Current.CancellationToken
        );

        added.ShouldFailWith(ErrorType.NotFound);
    }

    [Fact]
    public async Task TheMigrationsSeedTheRoles()
    {
        var roles = await DbContext
            .Roles.Select(role => new { role.Id, role.Name })
            .ToListAsync(TestContext.Current.CancellationToken);

        roles.ShouldBe(
            Role.List.Select(role => new { Id = role.Value, Name = (string?)role.Name }),
            ignoreOrder: true
        );
    }

    private async Task<UserId> CreateAsync(CancellationToken cancellationToken)
    {
        var created = await Identity.CreateUserAsync(
            UserName.From("Ada"),
            NewEmail(),
            Password,
            cancellationToken
        );
        return created.ShouldSucceed();
    }
}
