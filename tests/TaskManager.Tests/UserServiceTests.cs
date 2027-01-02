using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Tests;

public sealed class UserServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly UserService _service;

    public UserServiceTests()
    {
        var tokens = new TokenService(Options.Create(new JwtOptions { Key = new string('k', 48) }));
        _service = new UserService(_database.Db, new PasswordHasher<User>(), tokens, NullLogger<UserService>.Instance);
    }

    public void Dispose() => _database.Dispose();

    private static RegisterRequest Registration(string email = "Dana@Example.test") =>
        new("Dana", email, "correct-horse-battery");

    [Fact]
    public async Task Register_creates_a_regular_user_with_a_hashed_password()
    {
        var response = await _service.RegisterAsync(Registration());

        Assert.Equal(Roles.User, response.User.Role);
        Assert.Equal("dana@example.test", response.User.Email);
        Assert.NotEmpty(response.Token);
        Assert.DoesNotContain("correct-horse", Assert.Single(_database.Db.Users).PasswordHash);
    }

    [Fact]
    public async Task Register_rejects_a_duplicate_email_regardless_of_case()
    {
        await _service.RegisterAsync(Registration());

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Registration("DANA@example.TEST")));
    }

    [Theory]
    [InlineData("dana@example.test", "wrong-password")]
    [InlineData("nobody@example.test", "correct-horse-battery")]
    public async Task Login_rejects_bad_credentials_with_the_same_message(string email, string password)
    {
        await _service.RegisterAsync(Registration());

        var error = await Assert.ThrowsAsync<UnauthorizedException>(
            () => _service.LoginAsync(new LoginRequest(email, password)));
        Assert.Equal("Invalid email or password.", error.Message);
    }

    [Fact]
    public async Task Admin_can_promote_others_but_not_change_their_own_role()
    {
        var admin = _database.AddUser("Admin", Roles.Admin);
        var user = _database.AddUser("Eve");

        Assert.Equal(Roles.Admin, (await _service.ChangeRoleAsync(user.Id, Roles.Admin, admin)).Role);
        await Assert.ThrowsAsync<BadRequestException>(() => _service.ChangeRoleAsync(admin.Id, Roles.User, admin));
        await Assert.ThrowsAsync<BadRequestException>(() => _service.ChangeRoleAsync(user.Id, "Owner", admin));
    }

    [Fact]
    public async Task Register_rejects_a_name_that_is_blank_after_trimming()
    {
        var request = Registration() with { FullName = "  a   " };

        await Assert.ThrowsAsync<BadRequestException>(() => _service.RegisterAsync(request));
    }
}
