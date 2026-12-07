using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.CreditCards;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/credit-cards")]
public sealed class CreditCardsController(CreditCardService creditCardService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CreditCardResponse>>> List(bool includeArchived, CancellationToken cancellationToken) => Ok(await creditCardService.ListAsync(GetUserId(), includeArchived, cancellationToken));
    [HttpGet("{cardId:guid}")]
    public async Task<ActionResult<CreditCardResponse>> Get(Guid cardId, CancellationToken cancellationToken) { var card = await creditCardService.GetAsync(cardId, GetUserId(), cancellationToken); return card is null ? NotFound() : Ok(card); }
    [HttpPost]
    public async Task<ActionResult<CreditCardResponse>> Create(CreateCreditCardRequest request, CancellationToken cancellationToken)
    {
        try { var card = await creditCardService.CreateAsync(GetUserId(), new CreateCreditCardCommand(request.Name, request.CreditLimit, request.CurrencyCode, request.ClosingDay, request.DueDay, request.Color), DateTimeOffset.UtcNow, cancellationToken); return CreatedAtAction(nameof(Get), new { cardId = card.Id }, card); }
        catch (CreditCardConflictException) { return Conflict(); }
        catch (ArgumentException) { return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid credit card data." }); }
    }
    [HttpDelete("{cardId:guid}")]
    public async Task<IActionResult> Archive(Guid cardId, CancellationToken cancellationToken)
    {
        var archived = await creditCardService.ArchiveAsync(cardId, GetUserId(), DateTimeOffset.UtcNow, cancellationToken);
        return archived ? NoContent() : NotFound();
    }
    private Guid GetUserId() { var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub); return Guid.TryParse(value, out var id) ? id : throw new InvalidOperationException("Authenticated user identity is invalid."); }
}
public sealed record CreateCreditCardRequest(string Name, decimal CreditLimit, string CurrencyCode, int ClosingDay, int DueDay, string? Color = null);
