using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Incomes;
using FinanceManager.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/incomes")]
public sealed class IncomesController(IncomeService incomeService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<IncomeResponse>>> List(DateOnly? from, DateOnly? to, string? currency, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await incomeService.ListAsync(GetUserId(), from, to, currency, cancellationToken));
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid income filters." });
        }
    }

    [HttpGet("{incomeId:guid}")]
    public async Task<ActionResult<IncomeResponse>> Get(Guid incomeId, CancellationToken cancellationToken)
    {
        var income = await incomeService.GetAsync(incomeId, GetUserId(), cancellationToken);
        return income is null ? NotFound() : Ok(income);
    }

    [HttpPost]
    public async Task<ActionResult<IncomeResponse>> Create(CreateIncomeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var income = await incomeService.CreateAsync(GetUserId(), new CreateIncomeCommand(request.CategoryId, request.Amount, request.CurrencyCode, request.OccurredOn, request.Description), DateTimeOffset.UtcNow, cancellationToken);
            return CreatedAtAction(nameof(Get), new { incomeId = income.Id }, income);
        }
        catch (IncomeCategoryNotFoundException)
        {
            return NotFound();
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid income data." });
        }
    }

    [HttpPost("{incomeId:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid incomeId, CancellationToken cancellationToken) => ChangeStatus(incomeId, TransactionStatus.Confirmed, cancellationToken);

    [HttpPost("{incomeId:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid incomeId, CancellationToken cancellationToken) => ChangeStatus(incomeId, TransactionStatus.Cancelled, cancellationToken);

    [HttpDelete("{incomeId:guid}")]
    public async Task<IActionResult> Delete(Guid incomeId, CancellationToken cancellationToken) =>
        await incomeService.DeleteAsync(incomeId, GetUserId(), cancellationToken) ? NoContent() : NotFound();

    private async Task<IActionResult> ChangeStatus(Guid incomeId, TransactionStatus status, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await incomeService.ChangeStatusAsync(incomeId, GetUserId(), status, DateTimeOffset.UtcNow, cancellationToken);
            return changed ? NoContent() : NotFound();
        }
        catch (InvalidOperationException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "The income status cannot be changed." });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "The income was changed by another request." });
        }
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var userId) ? userId : throw new InvalidOperationException("Authenticated user identity is invalid.");
    }
}

public sealed record CreateIncomeRequest(Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description);
