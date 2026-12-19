using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FinanceManager.API.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class DesktopCreditTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreditIsCountedOnceAndOnlyOpenInstallmentsCanBeCancelled(bool migrateLegacyDatabase)
    {
        SQLitePCL.Batteries_V2.Init();
        var folder = Directory.CreateTempSubdirectory();
        var database = Path.Combine(folder.FullName, "test.db");
        var options = new DesktopHostOptions(database, folder.FullName);
        var account = new { email = "desktop@example.invalid", password = "TestPassword123" };
        var otherAccount = new { email = "other@example.invalid", password = "OtherPassword123" };
        Guid firstExpense;
        Guid isolatedCard;
        Guid category;
        try
        {
            await using (var app = FinanceManagerHost.Build([], options))
            {
                await DesktopHosting.InitializeDatabaseAsync(app);
                await app.StartAsync();
                using var client = Client(app.Urls.Single());
                await Call(client, "/auth/register", account, HttpStatusCode.Accepted);
                await Login(client, account);
                category = Id(await Call(client, "/categories", new { name = "Compras", type = 2 }));
                isolatedCard = Id(await Call(client, "/credit-cards", new
                {
                    name = "Cartão", creditLimit = 200m, currencyCode = "BRL", closingDay = 20, dueDay = 25
                }));
                firstExpense = Id(await Call(client, "/expenses", new
                {
                    categoryId = category, amount = 100.01m, currencyCode = "BRL", occurredOn = "2026-12-02",
                    description = "Compra parcelada", paymentMethod = 4, creditCardId = isolatedCard, installmentCount = 2
                }));
                await Call(client, "/auth/register", otherAccount, HttpStatusCode.Accepted);
                await app.StopAsync();
            }

            if (migrateLegacyDatabase)
            {
                await using var connection = new SqliteConnection($"Data Source={database};Pooling=False");
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    DROP INDEX "IX_invoice_items_ExpenseId";
                    ALTER TABLE invoice_items DROP COLUMN "ExpenseId";
                    ALTER TABLE recurring_transactions DROP COLUMN "ScheduleStartOn";
                    PRAGMA user_version = 0;
                    """;
                await command.ExecuteNonQueryAsync();
            }

            await using (var app = FinanceManagerHost.Build([], options))
            {
                await DesktopHosting.InitializeDatabaseAsync(app);
                await DesktopHosting.InitializeDatabaseAsync(app);
                await app.StartAsync();
                using var client = Client(app.Urls.Single());
                await Login(client, account);
                await AssertCredit(client, isolatedCard, 99.99m);
                Assert.Equal(2, (await Call(client, $"/expenses/{firstExpense}")).GetProperty("status").GetInt32());
                await AssertCredit(client, isolatedCard, 99.99m);
                var report = await Call(client, "/reports/cash-flow?currency=BRL&from=2026-12-01&to=2026-12-31");
                Assert.Equal(50.01m, report.GetProperty("confirmedExpense").GetDecimal());

                var futureExpense = Assert.Single((await Call(client, "/expenses?from=2027-01-01&to=2027-01-31")).EnumerateArray());
                var invoices = (await Call(client, "/invoices")).EnumerateArray().ToArray();
                var futureInvoice = Assert.Single(invoices, invoice => invoice.GetProperty("billingPeriod").GetString() == "2027-01-01");
                var currentInvoice = Assert.Single(invoices, invoice => invoice.GetProperty("billingPeriod").GetString() == "2026-12-01");
                await Call(client, $"/expenses/{Id(futureExpense)}", expected: HttpStatusCode.NoContent, method: "DELETE");
                await Call(client, $"/expenses/{Id(futureExpense)}", expected: HttpStatusCode.NotFound);
                Assert.Equal(0m, (await Call(client, $"/invoices/{Id(futureInvoice)}")).GetProperty("totalAmount").GetDecimal());
                await AssertCredit(client, isolatedCard, 149.99m);
                await Call(client, $"/invoices/{Id(currentInvoice)}/close", new { });
                await AssertCredit(client, isolatedCard, 149.99m);
                await Call(client, $"/invoices/{Id(currentInvoice)}/pay", new { });
                await AssertCredit(client, isolatedCard, 200m);

                var purchase = new
                {
                    categoryId = category, amount = 150m, currencyCode = "BRL", occurredOn = "2027-01-03",
                    description = "Compra na fatura aberta", paymentMethod = 4, creditCardId = isolatedCard
                };
                using var responseA = client.PostAsJsonAsync("/api/expenses", purchase);
                using var responseB = client.PostAsJsonAsync("/api/expenses", purchase);
                var results = await Task.WhenAll(responseA, responseB);
                try
                {
                    Assert.Single(results, result => result.StatusCode == HttpStatusCode.BadRequest);
                    var accepted = Assert.Single(results, result => result.StatusCode == HttpStatusCode.Created);
                    var expense = await accepted.Content.ReadFromJsonAsync<JsonElement>();
                    await Call(client, $"/invoices/{Id(futureInvoice)}/close", new { });
                    await Call(client, $"/expenses/{Id(expense)}/cancel", new { }, HttpStatusCode.Conflict);
                    await Call(client, $"/expenses/{Id(expense)}", expected: HttpStatusCode.Conflict, method: "DELETE");
                    await AssertCredit(client, isolatedCard, 50m);
                }
                finally
                {
                    foreach (var result in results) result.Dispose();
                }

                await VerifyInvoiceAndRecurrenceRules(client, category);
                await VerifyRecurringEntriesAndDeletion(client, category, otherAccount, account);
                await Login(client, otherAccount);
                Assert.Empty((await Call(client, "/invoices")).EnumerateArray());
                await Call(client, $"/expenses/{firstExpense}/cancel", new { }, HttpStatusCode.NotFound);
                await app.StopAsync();
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            folder.Delete(recursive: true);
        }
    }

    private static async Task VerifyInvoiceAndRecurrenceRules(HttpClient client, Guid categoryId)
    {
        var incomeCategory = Id(await Call(client, "/categories", new { name = "Salário", type = 1, color = "#ace0d0" }));
        var income = await Call(client, "/incomes", new
        {
            categoryId = incomeCategory, amount = 80m, currencyCode = "BRL", occurredOn = "2026-09-02"
        }, HttpStatusCode.Created);
        var expense = await Call(client, "/expenses", new
        {
            categoryId, amount = 15m, currencyCode = "BRL", occurredOn = "2026-09-03", paymentMethod = 1
        }, HttpStatusCode.Created);
        Assert.Equal(2, income.GetProperty("status").GetInt32());
        Assert.Equal(2, expense.GetProperty("status").GetInt32());
        const string septemberReport = "/reports/cash-flow?currency=BRL&from=2026-09-01&to=2026-09-30";
        Assert.Equal(65m, (await Call(client, septemberReport)).GetProperty("balance").GetDecimal());
        await Call(client, $"/incomes/{Id(income)}/cancel", new { }, HttpStatusCode.NoContent);
        await Call(client, $"/expenses/{Id(expense)}/cancel", new { }, HttpStatusCode.NoContent);
        Assert.Equal(0m, (await Call(client, septemberReport)).GetProperty("balance").GetDecimal());

        var card = Id(await Call(client, "/credit-cards", new
        {
            name = "Cartão de teste mensal", creditLimit = 100m, currencyCode = "BRL", closingDay = 20, dueDay = 25
        }));
        var invoiceRequest = new { creditCardId = card, currencyCode = "BRL", billingPeriod = "2026-10-01", dueOn = "2026-10-25" };
        var invoice = Id(await Call(client, "/invoices", invoiceRequest, HttpStatusCode.Created));
        var conflict = await Call(client, "/invoices", invoiceRequest, HttpStatusCode.Conflict);
        Assert.Contains("Já existe uma fatura", conflict.GetProperty("title").GetString());

        var manualItem = new
        {
            description = "Item manual", amount = 150m, purchasedOn = "2026-10-02",
            installmentCount = 1, installmentNumber = 1
        };
        await Call(client, $"/invoices/{invoice}/items", manualItem, HttpStatusCode.BadRequest);
        Assert.Equal(0m, (await Call(client, $"/invoices/{invoice}")).GetProperty("totalAmount").GetDecimal());
        await AssertCredit(client, card, 100m);
        await Call(client, $"/invoices/{invoice}/items", manualItem with { amount = 10m });
        await AssertCredit(client, card, 90m);
        var report = await Call(client, "/reports/cash-flow?currency=BRL&from=2026-10-01&to=2026-10-31");
        Assert.Equal(10m, report.GetProperty("confirmedExpense").GetDecimal());
        await Call(client, $"/invoices/{invoice}/close", new { });

        // A closed period in the middle of the schedule must also be skipped.
        var december = Id(await Call(client, "/invoices", invoiceRequest with
        {
            billingPeriod = "2026-12-01", dueOn = "2026-12-25"
        }));
        await Call(client, $"/invoices/{december}/close", new { });
        await Call(client, "/expenses", new
        {
            categoryId, amount = 89.99m, currencyCode = "BRL", occurredOn = "2026-10-02",
            paymentMethod = 4, creditCardId = card, installmentCount = 3
        }, HttpStatusCode.Created);
        var schedule = (await Call(client, $"/invoices?creditCardId={card}")).EnumerateArray()
            .Where(item => item.GetProperty("status").GetInt32() == 1)
            .OrderBy(item => item.GetProperty("billingPeriod").GetString())
            .Select(item => (item.GetProperty("billingPeriod").GetString()!, item.GetProperty("totalAmount").GetDecimal()))
            .ToArray();
        Assert.Equal(new[] { ("2026-11-01", 30m), ("2027-01-01", 30m), ("2027-02-01", 29.99m) }, schedule);
        await AssertCredit(client, card, 0.01m);

        const string description = "Assinatura da família";
        var recurrence = await Call(client, "/recurring-transactions", new
        {
            categoryId, type = 2, amount = 10m, currencyCode = "BRL", frequency = 2,
            nextOccurrenceOn = "2027-01-10", description
        });
        Assert.Equal(description, recurrence.GetProperty("description").GetString());
        var listed = Assert.Single((await Call(client, "/recurring-transactions")).EnumerateArray(), item => Id(item) == Id(recurrence));
        Assert.Equal(description, listed.GetProperty("description").GetString());
    }

    private static async Task VerifyRecurringEntriesAndDeletion(HttpClient client, Guid categoryId, object otherAccount, object account)
    {
        const string occurrenceReport = "/reports/cash-flow?currency=BRL&from=2024-02-01&to=2024-02-29";
        var series = new
        {
            categoryId, type = 2, amount = 12.50m, currencyCode = "BRL", frequency = 2,
            nextOccurrenceOn = "2024-01-31", endsOn = "2024-03-31", description = "Despesa recorrente"
        };
        var recurrence = Id(await Call(client, "/recurring-transactions", series));
        await Call(client, "/recurring-transactions/sync", new { }, HttpStatusCode.NoContent);
        await Call(client, "/recurring-transactions/sync", new { }, HttpStatusCode.NoContent);
        var entries = (await Call(client, "/expenses?from=2024-01-01&to=2024-03-31")).EnumerateArray().ToArray();
        Assert.Equal(new[] { "2024-01-31", "2024-02-29", "2024-03-31" },
            entries.Select(item => item.GetProperty("occurredOn").GetString()!).Order().ToArray());
        Assert.Equal(-12.50m, (await Call(client, occurrenceReport)).GetProperty("balance").GetDecimal());
        Assert.Empty((await Call(client, "/recurring-transactions/forecast?from=2024-01-01&to=2024-03-31")).EnumerateArray());

        var openEnded = Id(await Call(client, "/recurring-transactions", new
        {
            categoryId, type = 2, amount = 12.50m, currencyCode = "BRL", frequency = 2,
            nextOccurrenceOn = "2096-01-31", description = "Mensalidade sem prazo"
        }));
        const string forecastRange = "/recurring-transactions/forecast?from=2096-02-01&to=2096-04-30";
        var forecast = (await Call(client, forecastRange)).EnumerateArray()
            .Where(item => item.GetProperty("recurrenceId").GetGuid() == openEnded).ToArray();
        Assert.Equal(new[] { "2096-02-29", "2096-03-31", "2096-04-30" },
            forecast.Select(item => item.GetProperty("occurredOn").GetString()!));
        Assert.Empty((await Call(client, "/expenses?from=2096-01-01&to=2096-04-30")).EnumerateArray());
        await Call(client, $"/recurring-transactions/{openEnded}", expected: HttpStatusCode.NoContent, method: "DELETE");
        Assert.DoesNotContain((await Call(client, forecastRange)).EnumerateArray(),
            item => item.GetProperty("recurrenceId").GetGuid() == openEnded);

        var futureDate = DateTime.Today.AddMonths(2).ToString("yyyy-MM-dd");
        var future = Id(await Call(client, "/recurring-transactions", series with
        {
            nextOccurrenceOn = futureDate, endsOn = futureDate, description = "Recorrência futura"
        }));
        Assert.Contains((await Call(client, "/recurring-transactions")).EnumerateArray(), item => Id(item) == future);
        var forecastEnd = DateTime.Today.AddMonths(3).AddDays(1).ToString("yyyy-MM-dd");
        var oneDay = Assert.Single((await Call(client, $"/recurring-transactions/forecast?from={futureDate}&to={forecastEnd}")).EnumerateArray(),
            item => item.GetProperty("recurrenceId").GetGuid() == future);
        Assert.Equal(futureDate, oneDay.GetProperty("occurredOn").GetString());
        Assert.Empty((await Call(client, $"/expenses?from={futureDate}")).EnumerateArray());
        var planned = Id(await Call(client, "/expenses", new
        {
            categoryId, amount = 5m, currencyCode = "BRL", occurredOn = futureDate, paymentMethod = 1
        }, HttpStatusCode.Created));
        Assert.Contains((await Call(client, $"/expenses?from={futureDate}")).EnumerateArray(), item => Id(item) == planned);

        await Login(client, otherAccount);
        await Call(client, $"/recurring-transactions/{future}", expected: HttpStatusCode.NotFound, method: "DELETE");
        await Login(client, account);
        await Call(client, $"/recurring-transactions/{future}", expected: HttpStatusCode.NoContent, method: "DELETE");
        await Call(client, $"/recurring-transactions/{recurrence}", expected: HttpStatusCode.NoContent, method: "DELETE");
        Assert.Equal(-12.50m, (await Call(client, occurrenceReport)).GetProperty("balance").GetDecimal());

        var february = Assert.Single(entries, item => item.GetProperty("occurredOn").GetString() == "2024-02-29");
        await Call(client, $"/expenses/{Id(february)}", expected: HttpStatusCode.NoContent, method: "DELETE");
        await Call(client, "/recurring-transactions/sync", new { }, HttpStatusCode.NoContent);
        Assert.Equal(0m, (await Call(client, occurrenceReport)).GetProperty("balance").GetDecimal());
    }

    private static HttpClient Client(string origin)
    {
        var client = new HttpClient { BaseAddress = new Uri(origin) };
        client.DefaultRequestHeaders.Add("Origin", origin);
        return client;
    }

    private static Guid Id(JsonElement entry) => entry.GetProperty("id").GetGuid();

    private static async Task Login(HttpClient client, object credentials)
    {
        var response = await Call(client, "/auth/login", credentials);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response.GetProperty("accessToken").GetString());
    }

    private static async Task AssertCredit(HttpClient client, Guid card, decimal expected) =>
        Assert.Equal(expected, (await Call(client, $"/credit-cards/{card}")).GetProperty("availableLimit").GetDecimal());

    private static async Task<JsonElement> Call(HttpClient client, string path, object? payload = null, HttpStatusCode? expected = null, string? method = null)
    {
        using var response = method == "DELETE" ? await client.DeleteAsync("/api" + path) : payload is null
            ? await client.GetAsync("/api" + path)
            : await client.PostAsJsonAsync("/api" + path, payload);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(expected.HasValue ? response.StatusCode == expected : response.IsSuccessStatusCode,
            $"{path}: {(int)response.StatusCode} {body}");
        return string.IsNullOrEmpty(body) ? default : JsonSerializer.Deserialize<JsonElement>(body);
    }
}
