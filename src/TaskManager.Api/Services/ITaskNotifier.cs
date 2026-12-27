namespace TaskManager.Api.Services;

public interface ITaskNotifier
{
    Task TaskChangedAsync(int taskId, string action, IReadOnlyCollection<int> userIds);
}
