using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Entities;

namespace TaskManager.Tests;

public sealed class DataAccessTests : IDisposable
{
    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public void Default_categories_are_seeded()
    {
        Assert.Equal(["Learning", "Personal", "Work"],
            _database.Db.Categories.Select(c => c.Name).OrderBy(n => n));
    }

    [Fact]
    public async Task Email_must_be_unique()
    {
        _database.AddUser("Frank");
        _database.Db.Users.Add(new User { FullName = "Other", Email = "frank@example.test" });

        await Assert.ThrowsAsync<DbUpdateException>(() => _database.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_a_category_keeps_its_tasks()
    {
        var owner = _database.AddUser("Grace");
        _database.Db.Tasks.Add(new TaskItem { Title = "Keep me", CreatedById = owner.Id, CategoryId = 1 });
        await _database.Db.SaveChangesAsync();

        using var context = _database.NewContext();
        context.Categories.Remove(await context.Categories.SingleAsync(c => c.Id == 1));
        await context.SaveChangesAsync();

        Assert.Null((await context.Tasks.AsNoTracking().SingleAsync()).CategoryId);
    }

    [Fact]
    public async Task A_user_who_owns_tasks_cannot_be_deleted()
    {
        var owner = _database.AddUser("Heidi");
        _database.Db.Tasks.Add(new TaskItem { Title = "Owned", CreatedById = owner.Id });
        await _database.Db.SaveChangesAsync();

        using var context = _database.NewContext();
        context.Users.Remove(await context.Users.SingleAsync(u => u.Id == owner.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Category_names_are_unique_regardless_of_case()
    {
        _database.Db.Categories.Add(new Category { Name = "WORK" });

        await Assert.ThrowsAsync<DbUpdateException>(() => _database.Db.SaveChangesAsync());
    }
}
