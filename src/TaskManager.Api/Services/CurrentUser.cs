using System.Security.Claims;
using TaskManager.Api.Entities;

namespace TaskManager.Api.Services;

/// <summary>The caller's identity, passed to services so authorization is testable without HTTP.</summary>
public record CurrentUser(int Id, string Role)
{
    public bool IsAdmin => Role == Roles.Admin;

    public static CurrentUser From(ClaimsPrincipal principal) => new(
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
        principal.FindFirstValue(ClaimTypes.Role) ?? Roles.User);
}
