using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using TaskManager.Api.Services;

namespace TaskManager.Api.Hubs;

/// <summary>Live connections on this server, so a user's can be closed when their role changes.</summary>
public class TaskConnections : IUserConnections
{
    private readonly ConcurrentDictionary<string, (int UserId, HubCallerContext Context)> _open = new();

    public void Add(int userId, HubCallerContext context) => _open[context.ConnectionId] = (userId, context);

    public void Remove(string connectionId) => _open.TryRemove(connectionId, out _);

    public void Disconnect(int userId)
    {
        foreach (var connection in _open.Values.Where(c => c.UserId == userId))
            connection.Context.Abort();
    }
}
