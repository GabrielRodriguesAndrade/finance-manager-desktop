using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Goals;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/financial-goals")]
public sealed class FinancialGoalsController(FinancialGoalService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FinancialGoalResponse>>> List(CancellationToken ct) => Ok(await service.ListAsync(UserId(), ct));
    [HttpGet("{goalId:guid}")]
    public async Task<ActionResult<FinancialGoalResponse>> Get(Guid goalId, CancellationToken ct) { var value = await service.GetAsync(goalId, UserId(), ct); return value is null ? NotFound() : Ok(value); }
    [HttpPost]
    public async Task<ActionResult<FinancialGoalResponse>> Create(CreateFinancialGoalRequest request, CancellationToken ct)
    {
        try { var value = await service.CreateAsync(UserId(), new CreateFinancialGoalCommand(request.Name, request.TargetAmount, request.CurrencyCode, request.TargetDate), DateTimeOffset.UtcNow, ct); return CreatedAtAction(nameof(Get), new { goalId = value.Id }, value); }
        catch (ArgumentException) { return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid financial goal data." }); }
    }
    private Guid UserId() { var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub); return Guid.TryParse(sub, out var id) ? id : throw new InvalidOperationException(); }
}
public sealed record CreateFinancialGoalRequest(string Name, decimal TargetAmount, string CurrencyCode, DateOnly TargetDate);
