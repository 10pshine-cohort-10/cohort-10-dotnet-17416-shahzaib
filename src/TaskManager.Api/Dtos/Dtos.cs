using System.ComponentModel.DataAnnotations;
using TaskManager.Api.Entities;

namespace TaskManager.Api.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string Role, DateTime CreatedAt);

public record UserSummary(int Id, string FullName);

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

public record ChangeRoleRequest([Required] string Role);

public record CategoryDto(int Id, string Name);

public record CreateCategoryRequest([Required, StringLength(50, MinimumLength = 1)] string Name);

public record SaveTaskRequest(
    [Required, StringLength(200)] string Title,
    [StringLength(2000)] string? Description,
    [EnumDataType(typeof(TaskState))] TaskState Status,
    [EnumDataType(typeof(TaskPriority))] TaskPriority Priority,
    DateOnly? DueDate,
    int? CategoryId,
    int? AssignedToId);

public record TaskDto(
    int Id,
    string Title,
    string? Description,
    TaskState Status,
    TaskPriority Priority,
    DateOnly? DueDate,
    int? CategoryId,
    string? CategoryName,
    int CreatedById,
    string CreatedByName,
    int? AssignedToId,
    string? AssignedToName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool CanDelete,
    bool CanReassign);

public class TaskQuery
{
    public string? Search { get; set; }
    public TaskState? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public int? CategoryId { get; set; }
    public int? AssignedToId { get; set; }
    [Range(1, 1_000_000)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record DashboardDto(int Pending, int InProgress, int Completed, int Total);

/// <summary>Portable task shape used by export and import. Ids are deliberately left out.</summary>
public record TaskTransfer(
    [Required, StringLength(200)] string Title,
    [StringLength(2000)] string? Description,
    [EnumDataType(typeof(TaskState))] TaskState Status,
    [EnumDataType(typeof(TaskPriority))] TaskPriority Priority,
    DateOnly? DueDate,
    [StringLength(50)] string? Category);

public record ImportResult(int Imported);
