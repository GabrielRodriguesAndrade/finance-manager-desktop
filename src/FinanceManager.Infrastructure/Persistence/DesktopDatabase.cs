using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinanceManager.Infrastructure.Persistence;

public static class DesktopDatabase
{
    private const int CurrentVersion = 2;

    public static async Task InitializeAsync(FinanceManagerDbContext database, CancellationToken cancellationToken)
    {
        // New files are created from the current model. Existing files advance one version at a time.
        var created = await database.Database.EnsureCreatedAsync(cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        using var command = database.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "PRAGMA user_version;";
        var version = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        if (version > CurrentVersion)
            throw new InvalidOperationException("Este banco foi atualizado por uma versão mais recente do Finance Manager.");

        if (version == 0)
        {
            if (!created)
            {
                // Also handles a new file whose schema was created before a previous startup was interrupted.
                command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('invoice_items') WHERE name = 'ExpenseId';";
                if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
                    await database.Database.ExecuteSqlRawAsync(LinkLegacyExpenses, cancellationToken);
            }

        }

        if (version < 2)
        {
            if (!created)
            {
                command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('recurring_transactions') WHERE name = 'ScheduleStartOn';";
                if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 0)
                    await database.Database.ExecuteSqlRawAsync(
                        """ALTER TABLE recurring_transactions ADD COLUMN "ScheduleStartOn" TEXT NULL;""", cancellationToken);
            }

            await database.Database.ExecuteSqlRawAsync("PRAGMA user_version = 2;", cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private const string LinkLegacyExpenses = """
        ALTER TABLE invoice_items ADD COLUMN "ExpenseId" TEXT NULL;
        CREATE UNIQUE INDEX "IX_invoice_items_ExpenseId" ON invoice_items ("ExpenseId");

        -- Link only one-to-one matches. Manual items and ambiguous historical entries are preserved.
        WITH candidates AS (
            SELECT i."Id" AS ItemId, e."Id" AS ExpenseId,
                COUNT(*) OVER (PARTITION BY i."Id") AS ExpenseMatches,
                COUNT(*) OVER (PARTITION BY e."Id") AS ItemMatches
            FROM invoice_items AS i
            JOIN invoices AS f ON f."Id" = i."InvoiceId" AND f."UserId" = i."UserId"
            JOIN expenses AS e ON e."UserId" = f."UserId" AND e."CreditCardId" = f."CreditCardId"
                AND e."PaymentMethod" = 'CreditCard' AND e."AmountAmount" = i."AmountAmount"
                AND e."AmountCurrencyCode" = i."AmountCurrencyCode"
                AND e."InstallmentNumber" = i."InstallmentNumber" AND e."InstallmentCount" = i."InstallmentCount"
                AND COALESCE(NULLIF(TRIM(e."Description"), ''), 'Compra no crédito') = i."Description"
            JOIN expenses AS first ON first."UserId" = e."UserId" AND first."PurchaseId" = e."PurchaseId"
                AND first."InstallmentNumber" = 1 AND first."OccurredOn" = i."PurchasedOn"
        )
        UPDATE invoice_items AS i SET "ExpenseId" = candidates.ExpenseId
        FROM candidates WHERE candidates.ItemId = i."Id" AND ExpenseMatches = 1 AND ItemMatches = 1;

        DELETE FROM invoice_items
        WHERE "InvoiceId" IN (SELECT "Id" FROM invoices WHERE "Status" = 'Open')
            AND "ExpenseId" IN (SELECT "Id" FROM expenses WHERE "Status" = 'Cancelled');
        """;
}
