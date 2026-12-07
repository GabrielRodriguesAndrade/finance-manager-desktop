using System;
using FinanceManager.Application.Authentication;
using FinanceManager.Application.Categories;
using FinanceManager.Application.Incomes;
using FinanceManager.Application.Expenses;
using FinanceManager.Application.Dashboard;
using FinanceManager.Application.CreditCards;
using FinanceManager.Application.Invoices;
using FinanceManager.Application.Goals;
using FinanceManager.Application.Recurring;
using FinanceManager.Infrastructure.Authentication;
using FinanceManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinanceManager.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, JwtTokenOptions jwtTokenOptions, bool useSqlite = false)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<FinanceManagerDbContext>(options =>
        {
            if (useSqlite)
                options.UseSqlite(connectionString);
            else
                options.UseNpgsql(connectionString, npgsqlOptions => npgsqlOptions.EnableRetryOnFailure());
        });
        services.AddScoped<IUserRegistrationStore, UserRegistrationStore>();
        services.AddSingleton<IPasswordHasher, PasswordHasherAdapter>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddSingleton<IPasswordResetTokenGenerator>(provider =>
            (RefreshTokenGenerator)provider.GetRequiredService<IRefreshTokenGenerator>());
        services.AddSingleton(jwtTokenOptions);
        services.AddSingleton<IAccessTokenGenerator, JwtAccessTokenGenerator>();
        services.AddScoped<IUserAuthenticationStore, UserRegistrationStore>();
        services.AddScoped<IRefreshTokenStore, UserRegistrationStore>();
        services.AddScoped<IPasswordResetStore, UserRegistrationStore>();
        services.AddScoped<ICategoryStore, CategoryStore>();
        services.AddScoped<IIncomeStore, IncomeStore>();
        services.AddScoped<IExpenseStore, ExpenseStore>();
        services.AddScoped<IDashboardStore, DashboardStore>();
        services.AddScoped<ICreditCardStore, CreditCardStore>();
        services.AddScoped<IInvoiceStore, InvoiceStore>();
        services.AddScoped<IFinancialGoalStore, FinancialGoalStore>();
        services.AddScoped<IRecurringTransactionStore, RecurringTransactionStore>();

        return services;
    }
}
