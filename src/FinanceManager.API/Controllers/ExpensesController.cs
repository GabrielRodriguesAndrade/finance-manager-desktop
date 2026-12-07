using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Expenses;
using FinanceManager.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/expenses")]
public sealed class ExpensesController(ExpenseService expenseService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExpenseResponse>>> List(DateOnly? from, DateOnly? to, string? currency, CancellationToken cancellationToken)
    {
        try { return Ok(await expenseService.ListAsync(GetUserId(), from, to, currency, cancellationToken)); }
        catch (ArgumentException) { return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid expense filters." }); }
    }

    [HttpGet("{expenseId:guid}")]
    public async Task<ActionResult<ExpenseResponse>> Get(Guid expenseId, CancellationToken cancellationToken)
    {
        var expense = await expenseService.GetAsync(expenseId, GetUserId(), cancellationToken);
        return expense is null ? NotFound() : Ok(expense);
    }

    [HttpPost]
    public async Task<ActionResult<ExpenseResponse>> Create(CreateExpenseRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var expense = await expenseService.CreateAsync(GetUserId(), new CreateExpenseCommand(request.CategoryId, request.Amount, request.CurrencyCode, request.OccurredOn, request.Description, request.PaymentMethod, request.CreditCardId, request.InstallmentCount), DateTimeOffset.UtcNow, cancellationToken);
            return CreatedAtAction(nameof(Get), new { expenseId = expense.Id }, expense);
        }
        catch (ExpenseCategoryNotFoundException) { return NotFound(); }
        catch (ExpenseCreditCardNotFoundException) { return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "An active card is required for card payments." }); }
        catch (ExpenseCreditLimitExceededException) { return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "The purchase exceeds the card's available credit." }); }
        catch (ArgumentException) { return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid expense data." }); }
    }

    [HttpPost("{expenseId:guid}/confirm")]
    public Task<IActionResult> Confirm(Guid expenseId, CancellationToken cancellationToken) => ChangeStatus(expenseId, TransactionStatus.Confirmed, cancellationToken);

    [HttpPost("{expenseId:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid expenseId, CancellationToken cancellationToken) => ChangeStatus(expenseId, TransactionStatus.Cancelled, cancellationToken);

    [HttpDelete("{expenseId:guid}")]
    public async Task<IActionResult> Delete(Guid expenseId, CancellationToken cancellationToken)
    {
        try { return await expenseService.DeleteAsync(expenseId, GetUserId(), cancellationToken) ? NoContent() : NotFound(); }
        catch (InvalidOperationException) { return ExpenseStatusConflict(); }
    }

    private async Task<IActionResult> ChangeStatus(Guid expenseId, TransactionStatus status, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await expenseService.ChangeStatusAsync(expenseId, GetUserId(), status, DateTimeOffset.UtcNow, cancellationToken);
            return changed ? NoContent() : NotFound();
        }
        catch (InvalidOperationException) { return ExpenseStatusConflict(); }
        catch (DbUpdateConcurrencyException) { return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "The expense was changed by another request." }); }
    }

    private ConflictObjectResult ExpenseStatusConflict() => Conflict(new ProblemDetails
    {
        Status = StatusCodes.Status409Conflict,
        Title = "Não foi possível alterar o lançamento. Uma parcela de crédito só pode ser cancelada se estiver vinculada a uma fatura aberta."
    });

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var userId) ? userId : throw new InvalidOperationException("Authenticated user identity is invalid.");
    }
}

public sealed record CreateExpenseRequest(Guid CategoryId, decimal Amount, string CurrencyCode, DateOnly OccurredOn, string? Description, PaymentMethod PaymentMethod = PaymentMethod.Cash, Guid? CreditCardId = null, int InstallmentCount = 1);
