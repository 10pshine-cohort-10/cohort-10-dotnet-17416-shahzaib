using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;

namespace TaskManager.Api.Services;

public interface ITaskService
{
    Task<PagedResult<TaskDto>> ListAsync(TaskQuery query, CurrentUser user);
    Task<TaskDto> GetAsync(int id, CurrentUser user);
    Task<TaskDto> CreateAsync(SaveTaskRequest request, CurrentUser user);
    Task<TaskDto> UpdateAsync(int id, SaveTaskRequest request, CurrentUser user);
    Task DeleteAsync(int id, CurrentUser user);
    Task<DashboardDto> GetDashboardAsync(CurrentUser user);
    Task<IReadOnlyList<TaskTransfer>> ExportAsync(CurrentUser user);
    Task<ImportResult> ImportAsync(IReadOnlyList<TaskTransfer> tasks, CurrentUser user);
}

/// <summary>
/// Access rules: administrators see and change everything. Other users see tasks they created
/// or are assigned to; only the creator may delete or reassign a task.
/// </summary>
public class TaskService(AppDbContext db, ITaskNotifier notifier, ILogger<TaskService> logger) : ITaskService
{
    public const int MaxImportSize = 500;

    public async Task<PagedResult<TaskDto>> ListAsync(TaskQuery query, CurrentUser user)
    {
        var tasks = VisibleTo(user);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            tasks = tasks.Where(t => t.Title.ToLower().Contains(term) ||
                                     (t.Description != null && t.Description.ToLower().Contains(term)));
        }
        if (query.Status is { } status) tasks = tasks.Where(t => t.Status == status);
        if (query.Priority is { } priority) tasks = tasks.Where(t => t.Priority == priority);
        if (query.CategoryId is { } category) tasks = tasks.Where(t => t.CategoryId == category);
        if (query.AssignedToId is { } assignee) tasks = tasks.Where(t => t.AssignedToId == assignee);

        var total = await tasks.CountAsync();
        var items = await WithRelations(tasks)
            .OrderBy(t => t.DueDate == null)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        return new PagedResult<TaskDto>(
            items.ConvertAll(t => ToDto(t, user)), total, query.Page, query.PageSize);
    }

    public async Task<TaskDto> GetAsync(int id, CurrentUser user) => ToDto(await FindAsync(id, user), user);

    public async Task<TaskDto> CreateAsync(SaveTaskRequest request, CurrentUser user)
    {
        await ValidateReferencesAsync(request);

        var now = DateTime.UtcNow;
        var task = new TaskItem { Title = "", CreatedById = user.Id, CreatedAt = now };
        Apply(task, request, now);
        db.Tasks.Add(task);
        await db.SaveChangesAsync();

        logger.LogInformation("User {UserId} created task {TaskId}", user.Id, task.Id);
        await notifier.TaskChangedAsync(task.Id, "created", Audience(task));
        return await GetAsync(task.Id, user);
    }

    public async Task<TaskDto> UpdateAsync(int id, SaveTaskRequest request, CurrentUser user)
    {
        var task = await FindAsync(id, user);
        if (request.AssignedToId != task.AssignedToId && !CanManage(task, user))
            throw new ForbiddenException("Only the task's creator or an administrator can reassign it.");
        await ValidateReferencesAsync(request);

        var previousAudience = Audience(task);
        var previousStatus = task.Status;
        Apply(task, request, DateTime.UtcNow);
        await db.SaveChangesAsync();

        logger.LogInformation("User {UserId} updated task {TaskId} ({PreviousStatus} -> {Status})",
            user.Id, id, previousStatus, task.Status);
        // Include the previous assignee so their view drops a task that moved away.
        await notifier.TaskChangedAsync(id, "updated", [.. previousAudience.Union(Audience(task))]);

        db.ChangeTracker.Clear();
        return ToDto(await FindAsync(id, user), user);
    }

    public async Task DeleteAsync(int id, CurrentUser user)
    {
        var task = await FindAsync(id, user);
        if (!CanManage(task, user))
            throw new ForbiddenException("Only the task's creator or an administrator can delete it.");

        var audience = Audience(task);
        db.Tasks.Remove(task);
        await db.SaveChangesAsync();

        logger.LogInformation("User {UserId} deleted task {TaskId}", user.Id, id);
        await notifier.TaskChangedAsync(id, "deleted", audience);
    }

    public async Task<DashboardDto> GetDashboardAsync(CurrentUser user)
    {
        var counts = await VisibleTo(user)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        var pending = counts.GetValueOrDefault(TaskState.Pending);
        var inProgress = counts.GetValueOrDefault(TaskState.InProgress);
        var completed = counts.GetValueOrDefault(TaskState.Completed);
        return new DashboardDto(pending, inProgress, completed, pending + inProgress + completed);
    }

    public async Task<IReadOnlyList<TaskTransfer>> ExportAsync(CurrentUser user)
    {
        var tasks = await VisibleTo(user).Include(t => t.Category).OrderBy(t => t.Id).ToListAsync();
        logger.LogInformation("User {UserId} exported {Count} tasks", user.Id, tasks.Count);
        return tasks.ConvertAll(t => new TaskTransfer(
            t.Title, t.Description, t.Status, t.Priority, t.DueDate, t.Category?.Name));
    }

    /// <summary>Imported tasks belong to, and are assigned to, the importing user.</summary>
    public async Task<ImportResult> ImportAsync(IReadOnlyList<TaskTransfer> tasks, CurrentUser user)
    {
        if (tasks.Count == 0 || tasks.Count > MaxImportSize)
            throw new BadRequestException($"Import between 1 and {MaxImportSize} tasks at a time.");

        // Grouped, because an older database may hold names that differ only in case.
        var categories = (await db.Categories.OrderBy(c => c.Id).ToListAsync())
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var created = new List<TaskItem>();

        foreach (var source in tasks)
        {
            if (source is null || string.IsNullOrWhiteSpace(source.Title))
                throw new BadRequestException("Every imported task needs a title.");

            created.Add(new TaskItem
            {
                Title = source.Title.Trim(),
                Description = Clean(source.Description),
                Status = source.Status,
                Priority = source.Priority,
                DueDate = source.DueDate,
                // Unknown category names are ignored: only administrators create categories.
                CategoryId = source.Category is not null && categories.TryGetValue(source.Category.Trim(), out var id) ? id : null,
                CreatedById = user.Id,
                AssignedToId = user.Id,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        db.Tasks.AddRange(created);
        await db.SaveChangesAsync();

        logger.LogInformation("User {UserId} imported {Count} tasks", user.Id, created.Count);
        await notifier.TaskChangedAsync(0, "imported", [user.Id]);
        return new ImportResult(created.Count);
    }

    private IQueryable<TaskItem> VisibleTo(CurrentUser user) =>
        user.IsAdmin
            ? db.Tasks
            : db.Tasks.Where(t => t.CreatedById == user.Id || t.AssignedToId == user.Id);

    private static IQueryable<TaskItem> WithRelations(IQueryable<TaskItem> tasks) =>
        tasks.Include(t => t.Category).Include(t => t.CreatedBy).Include(t => t.AssignedTo);

    // A task the caller cannot see is reported as missing, so ids of other users' tasks do not leak.
    private async Task<TaskItem> FindAsync(int id, CurrentUser user) =>
        await WithRelations(VisibleTo(user)).SingleOrDefaultAsync(t => t.Id == id)
        ?? throw new NotFoundException("Task not found.");

    private async Task ValidateReferencesAsync(SaveTaskRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            throw new BadRequestException("Title is required.");
        if (request.CategoryId is { } category && !await db.Categories.AnyAsync(c => c.Id == category))
            throw new BadRequestException("The selected category does not exist.");
        if (request.AssignedToId is { } assignee && !await db.Users.AnyAsync(u => u.Id == assignee))
            throw new BadRequestException("The selected assignee does not exist.");
    }

    private static void Apply(TaskItem task, SaveTaskRequest request, DateTime now)
    {
        task.Title = request.Title.Trim();
        task.Description = Clean(request.Description);
        task.Status = request.Status;
        task.Priority = request.Priority;
        task.DueDate = request.DueDate;
        task.CategoryId = request.CategoryId;
        task.AssignedToId = request.AssignedToId;
        task.UpdatedAt = now;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static bool CanManage(TaskItem task, CurrentUser user) => user.IsAdmin || task.CreatedById == user.Id;

    private static int[] Audience(TaskItem task) =>
        task.AssignedToId is { } assignee && assignee != task.CreatedById
            ? [task.CreatedById, assignee]
            : [task.CreatedById];

    private static TaskDto ToDto(TaskItem t, CurrentUser user) => new(
        t.Id, t.Title, t.Description, t.Status, t.Priority, t.DueDate,
        t.CategoryId, t.Category?.Name,
        t.CreatedById, t.CreatedBy.FullName,
        t.AssignedToId, t.AssignedTo?.FullName,
        t.CreatedAt, t.UpdatedAt,
        CanDelete: CanManage(t, user),
        CanReassign: CanManage(t, user));
}
