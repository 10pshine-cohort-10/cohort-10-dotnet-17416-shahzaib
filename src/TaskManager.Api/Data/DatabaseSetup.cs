using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Entities;

namespace TaskManager.Api.Data;

public static class DatabaseSetup
{
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration config)
    {
        var provider = config["Database:Provider"] ?? "SqlServer";
        var connection = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        return services.AddDbContext<AppDbContext>(options =>
        {
            if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
                options.UseSqlite(connection);
            else
                options.UseSqlServer(connection);
        });
    }

    /// <summary>Creates or migrates the database and seeds the configured administrator.</summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // The committed migrations target SQL Server. SQLite (local development and tests)
        // builds its schema straight from the model.
        if (db.Database.IsSqlServer())
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();

        var email = app.Configuration["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = app.Configuration["Seed:AdminPassword"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            return;
        if (await db.Users.AnyAsync(u => u.Email == email))
            return;

        var admin = new User
        {
            FullName = "Administrator",
            Email = email,
            Role = Roles.Admin,
            CreatedAt = DateTime.UtcNow
        };
        admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>()
            .HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
        app.Logger.LogInformation("Seeded administrator account {UserId}", admin.Id);
    }
}
