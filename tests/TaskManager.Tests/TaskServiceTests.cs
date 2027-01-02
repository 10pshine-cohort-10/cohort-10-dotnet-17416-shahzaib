using Microsoft.Extensions.Logging.Abstractions;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Tests;

public sealed class TaskServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly RecordingNotifier _notifier = new();
    private readonly TaskService _service;
    private readonly CurrentUser _alice, _bob, _carol, _admin;

    public TaskServiceTests()
    {
        _service = new TaskService(_database.Db, _notifier, NullLogger<TaskService>.Instance);
        _alice = _database.AddUser("Alice");
        _bob = _database.AddUser("Bob");
        _carol = _database.AddUser("Carol");
        _admin = _database.AddUser("Admin", Roles.Admin);
    }

    public void Dispose() => _database.Dispose();

    private static SaveTaskRequest Request(
        string title = "Write report",
        TaskState status = TaskState.Pending,
        TaskPriority priority = TaskPriority.Medium,
        int? assignee = null,
        int? category = null,
        DateOnly? due = null,
        string? description = null) =>
        new(title, description, status, priority, due, category, assignee);

    [Fact]
    public async Task Create_stores_task_and_notifies_creator_and_assignee()
    {
        var task = await _service.CreateAsync(Request("  Padded  ", assignee: _bob.Id, category: 1), _alice);

        Assert.Equal("Padded", task.Title);
        Assert.Equal("Alice", task.CreatedByName);
        Assert.Equal("Bob", task.AssignedToName);
        Assert.Equal("Work", task.CategoryName);
        var call = Assert.Single(_notifier.Calls);
        Assert.Equal("created", call.Action);
        Assert.Equal([_alice.Id, _bob.Id], call.UserIds);
    }

    [Theory]
    [InlineData(999, null)]
    [InlineData(null, 999)]
    public async Task Create_rejects_unknown_assignee_or_category(int? assignee, int? category)
    {
        await Assert.ThrowsAsync<BadRequestException>(
            () => _service.CreateAsync(Request(assignee: assignee, category: category), _alice));
    }

    [Fact]
    public async Task Users_see_only_their_tasks_while_admin_sees_all()
    {
        await _service.CreateAsync(Request("Alice's"), _alice);
        await _service.CreateAsync(Request("For Bob", assignee: _bob.Id), _alice);
        await _service.CreateAsync(Request("Carol's"), _carol);

        Assert.Equal(2, (await _service.ListAsync(new TaskQuery(), _alice)).Total);
        Assert.Equal(1, (await _service.ListAsync(new TaskQuery(), _bob)).Total);
        Assert.Equal(3, (await _service.ListAsync(new TaskQuery(), _admin)).Total);
    }

    [Fact]
    public async Task Another_users_task_is_reported_as_not_found()
    {
        var task = await _service.CreateAsync(Request(), _alice);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(task.Id, _carol));
        await Assert.ThrowsAsync<NotFoundException>(() => _service.UpdateAsync(task.Id, Request(), _carol));
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(task.Id, _carol));
    }

    [Fact]
    public async Task Assignee_may_change_status_but_not_reassign_or_delete()
    {
        var task = await _service.CreateAsync(Request(assignee: _bob.Id), _alice);

        var updated = await _service.UpdateAsync(
            task.Id, Request(status: TaskState.InProgress, assignee: _bob.Id), _bob);

        Assert.Equal(TaskState.InProgress, updated.Status);
        Assert.False(updated.CanDelete);
        await Assert.ThrowsAsync<ForbiddenException>(
            () => _service.UpdateAsync(task.Id, Request(assignee: _carol.Id), _bob));
        await Assert.ThrowsAsync<ForbiddenException>(() => _service.DeleteAsync(task.Id, _bob));
    }

    [Fact]
    public async Task Reassigning_notifies_the_previous_assignee_too()
    {
        var task = await _service.CreateAsync(Request(assignee: _bob.Id), _alice);

        var updated = await _service.UpdateAsync(task.Id, Request(assignee: _carol.Id), _alice);

        Assert.Equal("Carol", updated.AssignedToName);
        Assert.Equal([_alice.Id, _bob.Id, _carol.Id], _notifier.Calls[^1].UserIds.Order());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Creator_and_admin_can_delete(bool asAdmin)
    {
        var task = await _service.CreateAsync(Request(), _alice);

        await _service.DeleteAsync(task.Id, asAdmin ? _admin : _alice);

        Assert.Empty(_database.Db.Tasks);
    }

    [Fact]
    public async Task List_filters_searches_and_pages()
    {
        await _service.CreateAsync(Request("Buy milk", category: 2, due: new DateOnly(2027, 1, 3)), _alice);
        await _service.CreateAsync(Request("Study EF", priority: TaskPriority.High, description: "Read about MIGRATIONS"), _alice);
        await _service.CreateAsync(Request("Ship release", TaskState.Completed, due: new DateOnly(2027, 1, 1)), _alice);

        async Task<string[]> Titles(TaskQuery query) =>
            [.. (await _service.ListAsync(query, _alice)).Items.Select(t => t.Title)];

        Assert.Equal(["Study EF"], await Titles(new TaskQuery { Search = "migrations" }));
        Assert.Equal(["Study EF"], await Titles(new TaskQuery { Priority = TaskPriority.High }));
        Assert.Equal(["Ship release"], await Titles(new TaskQuery { Status = TaskState.Completed }));
        Assert.Equal(["Buy milk"], await Titles(new TaskQuery { CategoryId = 2 }));
        // Earliest due date first; tasks without a due date last.
        Assert.Equal(["Ship release", "Buy milk"], await Titles(new TaskQuery { PageSize = 2 }));
        Assert.Equal(["Study EF"], await Titles(new TaskQuery { Page = 2, PageSize = 2 }));
    }

    [Fact]
    public async Task Dashboard_counts_by_status_for_the_caller()
    {
        await _service.CreateAsync(Request(status: TaskState.Pending), _alice);
        await _service.CreateAsync(Request(status: TaskState.Completed), _alice);
        await _service.CreateAsync(Request(status: TaskState.InProgress), _carol);

        Assert.Equal(new DashboardDto(1, 0, 1, 2), await _service.GetDashboardAsync(_alice));
        Assert.Equal(new DashboardDto(1, 1, 1, 3), await _service.GetDashboardAsync(_admin));
    }

    [Fact]
    public async Task Export_then_import_gives_the_importer_their_own_copies()
    {
        await _service.CreateAsync(Request("Original", category: 3, priority: TaskPriority.High), _alice);

        var result = await _service.ImportAsync(await _service.ExportAsync(_alice), _bob);

        Assert.Equal(1, result.Imported);
        var copy = Assert.Single((await _service.ListAsync(new TaskQuery(), _bob)).Items);
        Assert.Equal(("Original", "Learning", "Bob", "Bob"),
            (copy.Title, copy.CategoryName, copy.CreatedByName, copy.AssignedToName));
    }

    [Fact]
    public async Task Import_is_all_or_nothing()
    {
        TaskTransfer[] items =
        [
            new("Good", null, TaskState.Pending, TaskPriority.Low, null, null),
            new("   ", null, TaskState.Pending, TaskPriority.Low, null, null)
        ];

        await Assert.ThrowsAsync<BadRequestException>(() => _service.ImportAsync(items, _alice));
        Assert.Empty(_database.Db.Tasks);
    }

    [Fact]
    public async Task A_blank_description_is_stored_as_empty()
    {
        var task = await _service.CreateAsync(Request(description: "   "), _alice);

        Assert.Null(task.Description);
    }

    [Fact]
    public async Task Import_matches_category_names_ignoring_case_and_spaces()
    {
        TaskTransfer[] items = [new("Imported", null, TaskState.Pending, TaskPriority.Low, null, " work ")];

        await _service.ImportAsync(items, _alice);

        Assert.Equal(1, Assert.Single(_database.Db.Tasks).CategoryId);
    }
}
