using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Api.Hubs;

/// <summary>Server-to-client only. Clients listen for "taskChanged" and then re-fetch over REST.</summary>
[Authorize]
public class TaskHub(TaskConnections connections, AppDbContext db) : Hub
{
    public const string AdminGroup = "admins";

    public override async Task OnConnectedAsync()
    {
        var caller = CurrentUser.From(Context.User!);
        connections.Add(caller.Id, Context);

        // Checked after registering: a role change either shows up here or closes this connection.
        var role = await db.Users.Where(u => u.Id == caller.Id).Select(u => u.Role).SingleOrDefaultAsync();
        if (role != caller.Role)
        {
            Context.Abort();
            return;
        }

        if (caller.IsAdmin)
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup);
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}

public class SignalRTaskNotifier(IHubContext<TaskHub> hub, ILogger<SignalRTaskNotifier> logger) : ITaskNotifier
{
    public async Task TaskChangedAsync(int taskId, string action, IReadOnlyCollection<int> userIds)
    {
        var message = new { taskId, action };
        try
        {
            await hub.Clients.Users(userIds.Select(id => id.ToString())).SendAsync("taskChanged", message);
            await hub.Clients.Group(TaskHub.AdminGroup).SendAsync("taskChanged", message);
        }
        catch (Exception ex)
        {
            // The change is already saved; a failed push must not turn it into an error response.
            logger.LogError(ex, "Could not broadcast {Action} for task {TaskId}", action, taskId);
        }
    }
}
