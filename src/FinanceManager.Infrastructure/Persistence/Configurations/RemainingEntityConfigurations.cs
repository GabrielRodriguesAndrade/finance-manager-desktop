using FinanceManager.Domain.Entities;
using FinanceManager.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceManager.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(invoice => invoice.Id);
        builder.Property(invoice => invoice.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(invoice => invoice.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(invoice => invoice.CreditCardId).HasColumnType("uuid").IsRequired();
        builder.Property(invoice => invoice.CurrencyCode).HasColumnType("char(3)").IsRequired();
        builder.Property(invoice => invoice.BillingPeriod).HasColumnType("date").IsRequired();
        builder.Property(invoice => invoice.DueOn).HasColumnType("date").IsRequired();
        builder.Property(invoice => invoice.Status).HasConversion<string>().HasMaxLength(9).IsRequired();
        builder.Property(invoice => invoice.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(invoice => invoice.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Ignore(invoice => invoice.Items);
        builder.Ignore(invoice => invoice.TotalAmount);
        builder.HasAlternateKey(invoice => new { invoice.Id, invoice.UserId });
        builder.HasIndex(invoice => new { invoice.CreditCardId, invoice.BillingPeriod }).IsUnique();
        builder.HasIndex(invoice => new { invoice.UserId, invoice.DueOn });
        builder.HasOne<User>().WithMany().HasForeignKey(invoice => invoice.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CreditCard>()
            .WithMany()
            .HasForeignKey(invoice => new { invoice.CreditCardId, invoice.UserId })
            .HasPrincipalKey(card => new { card.Id, card.UserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InvoiceItemConfiguration : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(EntityTypeBuilder<InvoiceItem> builder)
    {
        builder.ToTable("invoice_items");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(item => item.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(item => item.InvoiceId).HasColumnType("uuid").IsRequired();
        builder.Property(item => item.Description).HasMaxLength(200).IsRequired();
        builder.Property(item => item.PurchasedOn).HasColumnType("date").IsRequired();
        builder.Property(item => item.InstallmentNumber).IsRequired();
        builder.Property(item => item.InstallmentCount).IsRequired();
        builder.ComplexProperty(item => item.Amount, money => MoneyConfiguration.Configure(money, "Amount"));
        builder.HasIndex(item => new { item.UserId, item.InvoiceId });
        builder.HasIndex(item => item.ExpenseId).IsUnique();
        builder.HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(item => new { item.InvoiceId, item.UserId })
            .HasPrincipalKey(invoice => new { invoice.Id, invoice.UserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RecurringTransactionConfiguration : IEntityTypeConfiguration<RecurringTransaction>
{
    public void Configure(EntityTypeBuilder<RecurringTransaction> builder)
    {
        builder.ToTable("recurring_transactions");
        builder.HasKey(transaction => transaction.Id);
        builder.Property(transaction => transaction.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(transaction => transaction.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(transaction => transaction.CategoryId).HasColumnType("uuid").IsRequired();
        builder.Property(transaction => transaction.Type).HasConversion<string>().HasMaxLength(7).IsRequired();
        builder.Property(transaction => transaction.Frequency).HasConversion<string>().HasMaxLength(7).IsRequired();
        builder.Property(transaction => transaction.NextOccurrenceOn).HasColumnType("date").IsRequired().IsConcurrencyToken();
        builder.Property(transaction => transaction.ScheduleStartOn).HasColumnType("date");
        builder.Property(transaction => transaction.IsActive).IsConcurrencyToken();
        builder.Property(transaction => transaction.EndsOn).HasColumnType("date");
        builder.Property(transaction => transaction.Description).HasMaxLength(500);
        builder.Property(transaction => transaction.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(transaction => transaction.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.ComplexProperty(transaction => transaction.Amount, money => MoneyConfiguration.Configure(money, "Amount"));
        builder.HasIndex(transaction => new { transaction.UserId, transaction.NextOccurrenceOn });
        builder.HasOne<User>().WithMany().HasForeignKey(transaction => transaction.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(transaction => new { transaction.CategoryId, transaction.UserId })
            .HasPrincipalKey(category => new { category.Id, category.UserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FinancialGoalConfiguration : IEntityTypeConfiguration<FinancialGoal>
{
    public void Configure(EntityTypeBuilder<FinancialGoal> builder)
    {
        builder.ToTable("financial_goals");
        builder.HasKey(goal => goal.Id);
        builder.Property(goal => goal.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(goal => goal.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(goal => goal.Name).HasMaxLength(100).IsRequired();
        builder.Property(goal => goal.TargetDate).HasColumnType("date").IsRequired();
        builder.Property(goal => goal.Status).HasConversion<string>().HasMaxLength(8).IsRequired();
        builder.Property(goal => goal.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(goal => goal.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.ComplexProperty(goal => goal.TargetAmount, money => MoneyConfiguration.Configure(money, "TargetAmount"));
        builder.HasIndex(goal => new { goal.UserId, goal.TargetDate });
        builder.HasOne<User>().WithMany().HasForeignKey(goal => goal.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal static class MoneyConfiguration
{
    public static void Configure(ComplexPropertyBuilder<Money> builder, string columnPrefix)
    {
        builder.Property(money => money.Amount)
            .HasColumnName($"{columnPrefix}Amount")
            .HasPrecision(18, 2)
            .IsRequired();
        builder.Property(money => money.CurrencyCode)
            .HasColumnName($"{columnPrefix}CurrencyCode")
            .HasColumnType("char(3)")
            .IsRequired();
    }
}
