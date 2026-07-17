using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.backend.Migrations
{
    /// <inheritdoc />
    public partial class R20HotIndexesAndPurchaseHistoryUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PurchaseHistories",
                type: "citext",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255);

            // R20-B4: consolida duplicatas (ProfileId, Name) ANTES de criar o índice único — com
            // Name agora citext, "Arroz" e "arroz" do mesmo perfil colidem e a criação do índice
            // falharia em bancos com dados legados. Mantém a linha mais recente somando TimesBought.
            migrationBuilder.Sql(@"
                UPDATE ""PurchaseHistories"" ph
                SET ""TimesBought"" = agg.total_bought,
                    ""LastBoughtAt"" = agg.last_bought
                FROM (
                    SELECT ""ProfileId"", ""Name"",
                           SUM(""TimesBought"") AS total_bought,
                           MAX(""LastBoughtAt"") AS last_bought
                    FROM ""PurchaseHistories""
                    GROUP BY ""ProfileId"", ""Name""
                    HAVING COUNT(*) > 1
                ) agg
                JOIN LATERAL (
                    SELECT ""Id""
                    FROM ""PurchaseHistories"" inner_ph
                    WHERE inner_ph.""ProfileId"" IS NOT DISTINCT FROM agg.""ProfileId""
                      AND inner_ph.""Name"" = agg.""Name""
                    ORDER BY ""LastBoughtAt"" DESC
                    LIMIT 1
                ) keep ON ph.""Id"" = keep.""Id""
                WHERE ph.""ProfileId"" IS NOT DISTINCT FROM agg.""ProfileId""
                  AND ph.""Name"" = agg.""Name"";

                DELETE FROM ""PurchaseHistories""
                WHERE ""Id"" IN (
                    SELECT ""Id"" FROM (
                        SELECT ""Id"",
                               ROW_NUMBER() OVER (PARTITION BY ""ProfileId"", ""Name"" ORDER BY ""LastBoughtAt"" DESC) AS rn
                        FROM ""PurchaseHistories""
                    ) ranked
                    WHERE ranked.rn > 1
                );
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Users_FamilyId",
                table: "Users",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingItems_ProfileId_IsChecked_CheckedAt",
                table: "ShoppingItems",
                columns: new[] { "ProfileId", "IsChecked", "CheckedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Recipes_ProfileId",
                table: "Recipes",
                column: "ProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseHistories_ProfileId_Name",
                table: "PurchaseHistories",
                columns: new[] { "ProfileId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PantryItems_ProfileId",
                table: "PantryItems",
                column: "ProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_ProfileId",
                table: "MealPlans",
                column: "ProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs",
                columns: new[] { "ProfileId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_FamilyId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingItems_ProfileId_IsChecked_CheckedAt",
                table: "ShoppingItems");

            migrationBuilder.DropIndex(
                name: "IX_Recipes_ProfileId",
                table: "Recipes");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseHistories_ProfileId_Name",
                table: "PurchaseHistories");

            migrationBuilder.DropIndex(
                name: "IX_PantryItems_ProfileId",
                table: "PantryItems");

            migrationBuilder.DropIndex(
                name: "IX_MealPlans_ProfileId",
                table: "MealPlans");

            migrationBuilder.DropIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PurchaseHistories",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "citext",
                oldMaxLength: 255);
        }
    }
}
