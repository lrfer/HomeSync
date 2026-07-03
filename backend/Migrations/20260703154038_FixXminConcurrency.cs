using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.Migrations
{
    /// <inheritdoc />
    public partial class FixXminConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Version", table: "Users");
            migrationBuilder.DropColumn(name: "Version", table: "UserProfiles");
            migrationBuilder.DropColumn(name: "Version", table: "SystemLogs");
            migrationBuilder.DropColumn(name: "Version", table: "ShoppingItems");
            migrationBuilder.DropColumn(name: "Version", table: "RefreshTokens");
            migrationBuilder.DropColumn(name: "Version", table: "Recipes");
            migrationBuilder.DropColumn(name: "Version", table: "PurchaseHistories");
            migrationBuilder.DropColumn(name: "Version", table: "PasswordResetTokens");
            migrationBuilder.DropColumn(name: "Version", table: "PantryItems");
            migrationBuilder.DropColumn(name: "Version", table: "MealPlans");
            migrationBuilder.DropColumn(name: "Version", table: "GlobalProducts");
            migrationBuilder.DropColumn(name: "Version", table: "FamilyAuditLogs");
            migrationBuilder.DropColumn(name: "Version", table: "Families");
            migrationBuilder.DropColumn(name: "Version", table: "DietLogs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "Version", table: "Users", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "UserProfiles", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "SystemLogs", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "ShoppingItems", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "RefreshTokens", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "Recipes", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "PurchaseHistories", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "PasswordResetTokens", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "PantryItems", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "MealPlans", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "GlobalProducts", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "FamilyAuditLogs", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "Families", type: "integer", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "Version", table: "DietLogs", type: "integer", nullable: false, defaultValue: 0);
        }
    }
}
