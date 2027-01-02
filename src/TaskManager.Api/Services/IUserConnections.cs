namespace TaskManager.Api.Services;

public interface IUserConnections
{
    void Disconnect(int userId);
}
