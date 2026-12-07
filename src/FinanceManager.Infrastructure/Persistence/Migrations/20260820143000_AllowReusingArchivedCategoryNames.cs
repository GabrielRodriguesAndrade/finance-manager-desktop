using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinanceManager.Infrastructure.Persistence.Migrations;

[DbContext(typeof(FinanceManagerDbContext))]
[Migration("20260820143000_AllowReusingArchivedCategoryNames")]
public partial class AllowReusingArchivedCategoryNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_categories_UserId_Name_Type",
            table: "categories");

        migrationBuilder.CreateIndex(
            name: "IX_categories_UserId_Name_Type",
            table: "categories",
            columns: new[] { "UserId", "Name", "Type" },
            unique: true,
            filter: "\"IsArchived\" = false");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_categories_UserId_Name_Type",
            table: "categories");

        migrationBuilder.CreateIndex(
            name: "IX_categories_UserId_Name_Type",
            table: "categories",
            columns: new[] { "UserId", "Name", "Type" },
            unique: true);
    }
}
