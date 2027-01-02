using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Tests;

/// <summary>A real relational database in memory, so constraints and SQL translation are exercised.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public AppDbContext Db { get; }

    public TestDatabase()
    {
        _connection.Open();
        Db = NewContext();
        Db.Database.EnsureCreated();
    }

    public AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    public CurrentUser AddUser(string name, string role = Roles.User)
    {
        var user = new User { FullName = name, Email = $"{name.ToLower()}@example.test", Role = role };
        Db.Users.Add(user);
        Db.SaveChanges();
        return new CurrentUser(user.Id, role);
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}

public sealed class RecordingConnections : IUserConnections
{
    public List<int> Disconnected { get; } = [];

    public void Disconnect(int userId) => Disconnected.Add(userId);
}

public sealed class RecordingNotifier : ITaskNotifier
{
    public List<(int TaskId, string Action, int[] UserIds)> Calls { get; } = [];

    public Task TaskChangedAsync(int taskId, string action, IReadOnlyCollection<int> userIds)
    {
        Calls.Add((taskId, action, [.. userIds]));
        return Task.CompletedTask;
    }
}
