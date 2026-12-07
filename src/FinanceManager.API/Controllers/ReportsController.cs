using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(DashboardService dashboardService) : ControllerBase
{
    [HttpGet("cash-flow")]
    public async Task<ActionResult<DashboardResponse>> CashFlow(string currency, DateOnly from, DateOnly to, CancellationToken ct)
    {
        try { return Ok(await dashboardService.GetAsync(UserId(), currency, from, to, ct)); }
        catch (ArgumentException) { return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid report parameters." }); }
    }
    private Guid UserId() { var sub = User.FindFirstValue(JwtRegisteredClaimNames.Sub); return Guid.TryParse(sub, out var id) ? id : throw new InvalidOperationException(); }
}
