using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Api.Dtos;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

public class TasksController(ITaskService tasks) : ApiController
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TaskDto>>> List([FromQuery] TaskQuery query) =>
        await tasks.ListAsync(query, Caller);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TaskDto>> Get(int id) => await tasks.GetAsync(id, Caller);

    [HttpPost]
    public async Task<ActionResult<TaskDto>> Create(SaveTaskRequest request)
    {
        var task = await tasks.CreateAsync(request, Caller);
        return CreatedAtAction(nameof(Get), new { id = task.Id }, task);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<TaskDto>> Update(int id, SaveTaskRequest request) =>
        await tasks.UpdateAsync(id, request, Caller);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await tasks.DeleteAsync(id, Caller);
        return NoContent();
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromServices] Microsoft.Extensions.Options.IOptions<JsonOptions> json)
    {
        var data = await tasks.ExportAsync(Caller);
        return File(JsonSerializer.SerializeToUtf8Bytes(data, json.Value.JsonSerializerOptions),
            "application/json", "tasks.json");
    }

    [HttpPost("import")]
    // Room for 500 tasks with full-length text, even when every character needs several bytes.
    [RequestSizeLimit(8_000_000)]
    public async Task<ActionResult<ImportResult>> Import(List<TaskTransfer> items) =>
        await tasks.ImportAsync(items, Caller);
}
