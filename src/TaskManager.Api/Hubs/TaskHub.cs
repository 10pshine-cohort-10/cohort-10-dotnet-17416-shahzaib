using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Api.Hubs;

/// <summary>Server-to-client only. Clients listen for "taskChanged" and then re-fetch over REST.</summary>
[Authorize]
public class TaskHub : Hub
{
    public const string AdminGroup = "admins";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole(Roles.Admin) == true)
            await Groups.AddToGroupAsync(Context.ConnectionId, AdminGroup);
        await base.OnConnectedAsync();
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
