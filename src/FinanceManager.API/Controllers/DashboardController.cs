using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(DashboardService dashboardService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get(string currency, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await dashboardService.GetAsync(GetUserId(), currency, from, to, cancellationToken));
        }
        catch (ArgumentException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Invalid dashboard parameters." });
        }
    }

    private Guid GetUserId()
    {
        var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var userId) ? userId : throw new InvalidOperationException("Authenticated user identity is invalid.");
    }
}
