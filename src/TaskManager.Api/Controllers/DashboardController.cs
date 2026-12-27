using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Dtos;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

public class DashboardController(ITaskService tasks) : ApiController
{
    /// <summary>Counts for the caller's tasks, or for every task when the caller is an administrator.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get() => await tasks.GetDashboardAsync(Caller);
}
