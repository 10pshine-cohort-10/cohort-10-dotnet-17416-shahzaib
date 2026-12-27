namespace TaskManager.Api.Entities;

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
}

public enum TaskState { Pending, InProgress, Completed }

public enum TaskPriority { Low, Medium, High }

public class User
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    /// <summary>Always stored trimmed and lower-cased.</summary>
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.User;
    public DateTime CreatedAt { get; set; }
}

public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class TaskItem
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public TaskState Status { get; set; }
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateOnly? DueDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;

    public int? AssignedToId { get; set; }
    public User? AssignedTo { get; set; }
}
