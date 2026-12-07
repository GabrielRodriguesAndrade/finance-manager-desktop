using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Categories;
using FinanceManager.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController(CategoryService categoryService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CategoryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> List(CategoryType? type, bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        return Ok(await categoryService.ListAsync(GetUserId(), type, includeArchived, cancellationToken));
    }

    [HttpGet("{categoryId:guid}")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryResponse>> Get(Guid categoryId, CancellationToken cancellationToken)
    {
        var category = await categoryService.GetAsync(categoryId, GetUserId(), cancellationToken);
        return category is null ? NotFound() : Ok(category);
    }

    [HttpPost]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Create(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var category = await categoryService.CreateAsync(GetUserId(), new CreateCategoryCommand(request.Name, request.Type, request.Color, request.Icon), DateTimeOffset.UtcNow, cancellationToken);
            return CreatedAtAction(nameof(Get), new { categoryId = category.Id }, category);
        }
        catch (CategoryConflictException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "A category with this name and type already exists." });
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid category data." });
        }
    }

    [HttpPut("{categoryId:guid}")]
    [ProducesResponseType<CategoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryResponse>> Update(Guid categoryId, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var category = await categoryService.UpdateAsync(categoryId, GetUserId(), new UpdateCategoryCommand(request.Name, request.Color, request.Icon), DateTimeOffset.UtcNow, cancellationToken);
            return category is null ? NotFound() : Ok(category);
        }
        catch (CategoryConflictException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "A category with this name and type already exists." });
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid category data." });
        }
        catch (InvalidOperationException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid category data." });
        }
    }

    [HttpDelete("{categoryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(Guid categoryId, CancellationToken cancellationToken)
    {
        var archived = await categoryService.ArchiveAsync(categoryId, GetUserId(), DateTimeOffset.UtcNow, cancellationToken);
        return archived ? NoContent() : NotFound();
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var userId) ? userId : throw new InvalidOperationException("Authenticated user identity is invalid.");
    }
}

public sealed record CreateCategoryRequest(string Name, CategoryType Type, string? Color, string? Icon);

public sealed record UpdateCategoryRequest(string Name, string? Color, string? Icon);
