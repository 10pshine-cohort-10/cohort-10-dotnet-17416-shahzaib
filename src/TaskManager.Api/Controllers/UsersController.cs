using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

public class UsersController(IUserService users) : ApiController
{
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me() => await users.GetAsync(Caller.Id);

    /// <summary>Names and ids only, for the assignee picker.</summary>
    [HttpGet("assignable")]
    public async Task<ActionResult<IReadOnlyList<UserSummary>>> Assignable() =>
        Ok(await users.GetSummariesAsync());

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll() => Ok(await users.GetAllAsync());

    [HttpPut("{id:int}/role")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<UserDto>> ChangeRole(int id, ChangeRoleRequest request) =>
        await users.ChangeRoleAsync(id, request.Role, Caller);
}
