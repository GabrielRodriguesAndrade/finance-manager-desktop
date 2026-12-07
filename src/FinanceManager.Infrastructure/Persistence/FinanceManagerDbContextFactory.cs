using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinanceManager.Infrastructure.Persistence;

public sealed class FinanceManagerDbContextFactory : IDesignTimeDbContextFactory<FinanceManagerDbContext>
{
    public FinanceManagerDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__FinanceManagerDatabase");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = "Host=localhost;Database=finance_manager;Username=finance_manager_migrations;Pooling=false";
        }

        var options = new DbContextOptionsBuilder<FinanceManagerDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new FinanceManagerDbContext(options);
    }
}
