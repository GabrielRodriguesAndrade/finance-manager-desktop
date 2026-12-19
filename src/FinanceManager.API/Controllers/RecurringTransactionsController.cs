using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Recurring;
using FinanceManager.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace FinanceManager.API.Controllers;
[ApiController]
[Route("api/recurring-transactions")]
public sealed class RecurringTransactionsController(RecurringTransactionService service) : ControllerBase
{
    [HttpGet] public async Task<ActionResult<IReadOnlyList<RecurringTransactionResponse>>> List(CancellationToken ct) => Ok(await service.ListAsync(UserId(), ct));
    [HttpPost] public async Task<ActionResult<RecurringTransactionResponse>> Create(CreateRecurringTransactionRequest request, CancellationToken ct)
    { try { return Ok(await service.CreateAsync(UserId(), new CreateRecurringTransactionCommand(request.CategoryId, request.Type, request.Amount, request.CurrencyCode, request.Frequency, request.NextOccurrenceOn, request.EndsOn, request.Description), DateTimeOffset.UtcNow, ct)); } catch (ArgumentException) { return BadRequest(); } }

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(CancellationToken ct)
    {
        try
        {
            await service.SyncDueAsync(UserId(), DateTimeOffset.UtcNow, ct);
            return NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = "As recorrências foram atualizadas em outra operação. Tente novamente." });
        }
    }

    [HttpGet("forecast")]
    public async Task<ActionResult<IReadOnlyList<RecurringOccurrenceResponse>>> Forecast(
        DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (from is not { } start || to is not { } end) return BadRequest();
        try { return Ok(await service.ForecastAsync(UserId(), start, end, ct)); }
        catch (ArgumentException) { return BadRequest(); }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await service.DeleteAsync(UserId(), id, ct) ? NoContent() : NotFound();
    private Guid UserId() { var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub); return Guid.TryParse(sub, out var id) ? id : throw new InvalidOperationException(); }
}
public sealed record CreateRecurringTransactionRequest(Guid CategoryId, RecurringTransactionType Type, decimal Amount, string CurrencyCode, RecurrenceFrequency Frequency, DateOnly NextOccurrenceOn, DateOnly? EndsOn, string? Description);
