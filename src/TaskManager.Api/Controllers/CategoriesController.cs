using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManager.Api.Data;
using TaskManager.Api.Dtos;
using TaskManager.Api.Entities;
using TaskManager.Api.Services;

namespace TaskManager.Api.Controllers;

public class CategoriesController(AppDbContext db, ILogger<CategoriesController> logger) : ApiController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll() =>
        Ok(await db.Categories.OrderBy(c => c.Name).Select(c => new CategoryDto(c.Id, c.Name)).ToListAsync());

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CategoryDto>> Create(CreateCategoryRequest request)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
            throw new BadRequestException("Name is required.");
        if (await db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower()))
            throw new ConflictException("That category already exists.");

        var category = new Category { Name = name };
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            db.Entry(category).State = EntityState.Detached;
            if (await db.Categories.AnyAsync(c => c.Name == name))
                throw new ConflictException("That category already exists.");
            throw;
        }
        logger.LogInformation("User {UserId} created category {CategoryId}", Caller.Id, category.Id);
        return StatusCode(StatusCodes.Status201Created, new CategoryDto(category.Id, category.Name));
    }
}
