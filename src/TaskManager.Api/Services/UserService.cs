using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;

namespace TaskManager.Api.Services;

public interface IUserService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<UserDto> GetAsync(int id);
    Task<IReadOnlyList<UserDto>> GetAllAsync();
    Task<IReadOnlyList<UserSummary>> GetSummariesAsync();
    Task<UserDto> ChangeRoleAsync(int id, string role, CurrentUser actor);
}

public class UserService(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    ITokenService tokens,
    IUserConnections connections,
    ILogger<UserService> logger) : IUserService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = Normalize(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email))
            throw new ConflictException("An account with this email already exists.");

        // Self-registration never grants the Admin role.
        var fullName = request.FullName.Trim();
        if (fullName.Length < 2)
            throw new BadRequestException("Full name must be at least 2 characters.");

        var user = new User
        {
            FullName = fullName,
            Email = email,
            Role = Roles.User,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Another request can register the same email between the check above and this save.
            db.Entry(user).State = EntityState.Detached;
            if (await db.Users.AnyAsync(u => u.Email == email))
                throw new ConflictException("An account with this email already exists.");
            throw;
        }

        logger.LogInformation("User {UserId} registered", user.Id);
        return Authenticate(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var email = Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);

        // Unknown emails still pay for one hash check, so response time does not reveal which accounts exist.
        var result = hasher.VerifyHashedPassword(
            user ?? Placeholder, user?.PasswordHash ?? PlaceholderHash, request.Password);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Failed login attempt for user {UserId}", user?.Id);
            throw new UnauthorizedException("Invalid email or password.");
        }

        logger.LogInformation("User {UserId} logged in", user.Id);
        return Authenticate(user);
    }

    public async Task<UserDto> GetAsync(int id)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException("User not found.");
        return ToDto(user);
    }

    public async Task<IReadOnlyList<UserDto>> GetAllAsync() =>
        (await db.Users.AsNoTracking().OrderBy(u => u.FullName).ToListAsync()).ConvertAll(ToDto);

    public async Task<IReadOnlyList<UserSummary>> GetSummariesAsync() =>
        await db.Users.AsNoTracking().OrderBy(u => u.FullName)
            .Select(u => new UserSummary(u.Id, u.FullName)).ToListAsync();

    public async Task<UserDto> ChangeRoleAsync(int id, string role, CurrentUser actor)
    {
        if (role is not (Roles.Admin or Roles.User))
            throw new BadRequestException($"Role must be '{Roles.Admin}' or '{Roles.User}'.");
        // Also guarantees that at least one administrator always remains.
        if (id == actor.Id)
            throw new BadRequestException("You cannot change your own role.");

        User user;
        bool changed;
        try
        {
            // Two administrators demoting each other at once must not both succeed, so the actor
            // is checked again in the same serializable transaction that writes the new role.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            if (!await db.Users.AnyAsync(u => u.Id == actor.Id && u.Role == Roles.Admin))
                throw new ForbiddenException("Your administrator access has been removed.");

            user = await db.Users.FindAsync(id) ?? throw new NotFoundException("User not found.");
            changed = user.Role != role;
            user.Role = role;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (Exception ex) when (IsLockConflict(ex))
        {
            throw new ConflictException("Another change happened at the same time. Please try again.");
        }

        if (changed)
            connections.Disconnect(id);

        logger.LogInformation("User {ActorId} set role of user {UserId} to {Role}", actor.Id, id, role);
        return ToDto(user);
    }

    // SQL Server reports the losing side as a deadlock victim (1205), SQLite as busy or locked (5, 6).
    private static bool IsLockConflict(Exception? ex) => ex switch
    {
        null => false,
        SqlException { Number: 1205 } => true,
        SqliteException { SqliteErrorCode: 5 or 6 } => true,
        _ => IsLockConflict(ex.InnerException)
    };

    private static readonly User Placeholder = new() { FullName = "", Email = "" };

    private static readonly string PlaceholderHash =
        new PasswordHasher<User>().HashPassword(Placeholder, Guid.NewGuid().ToString());

    private AuthResponse Authenticate(User user)
    {
        var (token, expires) = tokens.Create(user);
        return new AuthResponse(token, expires, ToDto(user));
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private static UserDto ToDto(User u) => new(u.Id, u.FullName, u.Email, u.Role, u.CreatedAt);
}
