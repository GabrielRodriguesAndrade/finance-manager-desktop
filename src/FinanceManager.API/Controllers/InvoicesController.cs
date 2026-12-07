using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinanceManager.Application.Expenses;
using FinanceManager.Application.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace FinanceManager.API.Controllers;

[ApiController]
[Route("api/invoices")]
public sealed class InvoicesController(InvoiceService invoiceService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InvoiceResponse>>> List(Guid? creditCardId, CancellationToken cancellationToken) => Ok(await invoiceService.ListAsync(UserId(), creditCardId, cancellationToken));

    [HttpGet("{invoiceId:guid}")]
    public async Task<ActionResult<InvoiceResponse>> Get(Guid invoiceId, CancellationToken cancellationToken) { var result = await invoiceService.GetAsync(invoiceId, UserId(), cancellationToken); return result is null ? NotFound() : Ok(result); }
    [HttpPost]
    public async Task<ActionResult<InvoiceResponse>> Create(CreateInvoiceRequest request, CancellationToken cancellationToken)
    {
        try { var result = await invoiceService.CreateAsync(UserId(), new CreateInvoiceCommand(request.CreditCardId, request.CurrencyCode, request.BillingPeriod, request.DueOn), DateTimeOffset.UtcNow, cancellationToken); return CreatedAtAction(nameof(Get), new { invoiceId = result.Id }, result); }
        catch (InvoiceCardNotFoundException) { return NotFound(); }
        catch (InvoiceAlreadyExistsException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Já existe uma fatura para este cartão e mês." });
        }
        catch (ArgumentException) { return BadRequest(); }
    }
    [HttpPost("{invoiceId:guid}/items")]
    public async Task<ActionResult<InvoiceResponse>> AddItem(Guid invoiceId, AddInvoiceItemRequest request, CancellationToken cancellationToken)
    {
        try { var result = await invoiceService.AddItemAsync(invoiceId, UserId(), new AddInvoiceItemCommand(request.Description, request.Amount, request.PurchasedOn, request.InstallmentNumber, request.InstallmentCount), DateTimeOffset.UtcNow, cancellationToken); return result is null ? NotFound() : Ok(result); }
        catch (ExpenseCreditLimitExceededException)
        {
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "The invoice item exceeds the card's available credit." });
        }
        catch (ArgumentException) { return BadRequest(); }
        catch (InvalidOperationException) { return BadRequest(); }
    }

    [HttpPost("{invoiceId:guid}/close")]
    public Task<ActionResult<InvoiceResponse>> Close(Guid invoiceId, CancellationToken cancellationToken) => ChangeStatus(invoiceId, false, cancellationToken);

    [HttpPost("{invoiceId:guid}/pay")]
    public Task<ActionResult<InvoiceResponse>> Pay(Guid invoiceId, CancellationToken cancellationToken) => ChangeStatus(invoiceId, true, cancellationToken);

    private async Task<ActionResult<InvoiceResponse>> ChangeStatus(Guid invoiceId, bool markPaid, CancellationToken cancellationToken)
    {
        try
        {
            var result = markPaid
                ? await invoiceService.MarkPaidAsync(invoiceId, UserId(), DateTimeOffset.UtcNow, cancellationToken)
                : await invoiceService.CloseAsync(invoiceId, UserId(), DateTimeOffset.UtcNow, cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException)
        {
            return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "The invoice status cannot be changed." });
        }
    }
    private Guid UserId() { var value = User.FindFirstValue(JwtRegisteredClaimNames.Sub); return Guid.TryParse(value, out var id) ? id : throw new InvalidOperationException(); }
}
public sealed record CreateInvoiceRequest(Guid CreditCardId, string CurrencyCode, DateOnly BillingPeriod, DateOnly DueOn);
public sealed record AddInvoiceItemRequest(string Description, decimal Amount, DateOnly PurchasedOn, int InstallmentNumber, int InstallmentCount);
