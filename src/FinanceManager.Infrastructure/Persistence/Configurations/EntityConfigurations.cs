using FinanceManager.Domain.Entities;
using FinanceManager.Domain.Enums;
using FinanceManager.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceManager.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(user => user.Email).HasMaxLength(254).IsRequired();
        builder.Property(user => user.NormalizedEmail).HasMaxLength(254).IsRequired();
        builder.Property(user => user.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(user => user.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(user => user.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(user => user.NormalizedEmail).IsUnique();
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(token => token.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(token => token.FamilyId).HasColumnType("uuid").IsRequired();
        builder.Property(token => token.TokenHash).HasMaxLength(512).IsRequired();
        builder.Property(token => token.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.UsedAtUtc).HasColumnType("timestamp with time zone");
        builder.Property(token => token.RevokedAtUtc).HasColumnType("timestamp with time zone");
        builder.Property(token => token.ReplacedByTokenId).HasColumnType("uuid");
        builder.Property(token => token.Version).IsConcurrencyToken().IsRequired();
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => new { token.UserId, token.ExpiresAtUtc });
        builder.HasIndex(token => token.FamilyId);
        builder.HasOne<User>().WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("password_reset_tokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(token => token.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(token => token.TokenHash).HasMaxLength(512).IsRequired();
        builder.Property(token => token.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.ExpiresAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(token => token.UsedAtUtc).HasColumnType("timestamp with time zone");
        builder.Property(token => token.RevokedAtUtc).HasColumnType("timestamp with time zone");
        builder.Property(token => token.Version).IsConcurrencyToken().IsRequired();
        builder.HasIndex(token => token.TokenHash).IsUnique();
        builder.HasIndex(token => new { token.UserId, token.ExpiresAtUtc });
        builder.HasOne<User>().WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories");
        builder.HasKey(category => category.Id);
        builder.Property(category => category.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(category => category.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(category => category.Name).HasMaxLength(100).IsRequired();
        builder.Property(category => category.Type).HasConversion<string>().HasMaxLength(7).IsRequired();
        builder.Property(category => category.Color).HasMaxLength(7);
        builder.Property(category => category.Icon).HasMaxLength(50);
        builder.Property(category => category.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(category => category.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.HasAlternateKey(category => new { category.Id, category.UserId });
        builder.HasIndex(category => new { category.UserId, category.Name, category.Type }).IsUnique().HasFilter("\"IsArchived\" = false");
        builder.HasOne<User>().WithMany().HasForeignKey(category => category.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class IncomeConfiguration : IEntityTypeConfiguration<Income>
{
    public void Configure(EntityTypeBuilder<Income> builder)
    {
        builder.ToTable("incomes");
        builder.HasKey(income => income.Id);
        builder.Property(income => income.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(income => income.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(income => income.CategoryId).HasColumnType("uuid").IsRequired();
        builder.Property(income => income.OccurredOn).HasColumnType("date").IsRequired();
        builder.Property(income => income.Description).HasMaxLength(500);
        builder.Property(income => income.Status).HasConversion<string>().HasMaxLength(9).IsRequired();
        builder.Property(income => income.Version).IsConcurrencyToken().IsRequired();
        builder.Property(income => income.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(income => income.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.ComplexProperty(income => income.Amount, money => MoneyConfiguration.Configure(money, "Amount"));
        builder.HasIndex(income => new { income.UserId, income.OccurredOn });
        builder.HasOne<User>().WithMany().HasForeignKey(income => income.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(income => new { income.CategoryId, income.UserId })
            .HasPrincipalKey(category => new { category.Id, category.UserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>
{
    public void Configure(EntityTypeBuilder<Expense> builder)
    {
        builder.ToTable("expenses");
        builder.HasKey(expense => expense.Id);
        builder.Property(expense => expense.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(expense => expense.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(expense => expense.CategoryId).HasColumnType("uuid").IsRequired();
        builder.Property(expense => expense.OccurredOn).HasColumnType("date").IsRequired();
        builder.Property(expense => expense.Description).HasMaxLength(500);
        builder.Property(expense => expense.PaymentMethod).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(expense => expense.CreditCardId).HasColumnType("uuid");
        builder.Property(expense => expense.InstallmentCount).HasDefaultValue(1).IsRequired();
        builder.Property(expense => expense.InstallmentNumber).HasDefaultValue(1).IsRequired();
        builder.Property(expense => expense.PurchaseId).HasColumnType("uuid");
        builder.Property(expense => expense.Status).HasConversion<string>().HasMaxLength(9).IsRequired();
        builder.Property(expense => expense.Version).IsConcurrencyToken().IsRequired();
        builder.Property(expense => expense.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(expense => expense.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.ComplexProperty(expense => expense.Amount, money => MoneyConfiguration.Configure(money, "Amount"));
        builder.HasIndex(expense => new { expense.UserId, expense.OccurredOn });
        builder.HasIndex(expense => new { expense.UserId, expense.CreditCardId });
        builder.HasIndex(expense => new { expense.UserId, expense.PurchaseId });
        builder.HasOne<User>().WithMany().HasForeignKey(expense => expense.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(expense => new { expense.CategoryId, expense.UserId })
            .HasPrincipalKey(category => new { category.Id, category.UserId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CreditCard>()
            .WithMany()
            .HasForeignKey(expense => new { expense.CreditCardId, expense.UserId })
            .HasPrincipalKey(card => new { card.Id, card.UserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CreditCardConfiguration : IEntityTypeConfiguration<CreditCard>
{
    public void Configure(EntityTypeBuilder<CreditCard> builder)
    {
        builder.ToTable("credit_cards");
        builder.HasKey(card => card.Id);
        builder.Property(card => card.Id).HasColumnType("uuid").ValueGeneratedNever();
        builder.Property(card => card.UserId).HasColumnType("uuid").IsRequired();
        builder.Property(card => card.Name).HasMaxLength(100).IsRequired();
        builder.Property(card => card.ClosingDay).IsRequired();
        builder.Property(card => card.DueDay).IsRequired();
        builder.Property(card => card.Color).HasMaxLength(7).IsRequired();
        builder.Property(card => card.CreatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(card => card.UpdatedAtUtc).HasColumnType("timestamp with time zone").IsRequired();
        builder.ComplexProperty(card => card.CreditLimit, money => MoneyConfiguration.Configure(money, "CreditLimit"));
        builder.HasAlternateKey(card => new { card.Id, card.UserId });
        builder.HasIndex(card => new { card.UserId, card.Name }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(card => card.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
