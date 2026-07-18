using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.backend.Migrations
{
    /// <inheritdoc />
    public partial class UniqueMealPlanIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MealPlans_ProfileId",
                table: "MealPlans");

            // Antes de criar o índice único: (1) normaliza WeekStartDate para meia-noite (o
            // MealPlanWriter já grava assim, mas linhas legadas podiam ter hora) e (2) consolida
            // duplicatas por (ProfileId, semana) mantendo a linha com o JSON de entradas MAIS LONGO
            // (heurística de "mais dados") — senão a criação do índice único falharia em bancos
            // com duplicatas. Mesmo padrão de PurchaseHistory (R20-B4) e DietLog (R21-B1).
            migrationBuilder.Sql(@"
                UPDATE ""MealPlans"" SET ""WeekStartDate"" = date_trunc('day', ""WeekStartDate"");

                DELETE FROM ""MealPlans""
                WHERE ""Id"" IN (
                    SELECT ""Id"" FROM (
                        SELECT ""Id"",
                               ROW_NUMBER() OVER (
                                   PARTITION BY ""ProfileId"", ""WeekStartDate""
                                   ORDER BY length(""Entries"") DESC, ""Id"" ASC
                               ) AS rn
                        FROM ""MealPlans""
                    ) ranked
                    WHERE ranked.rn > 1
                );
            ");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_ProfileId_WeekStartDate",
                table: "MealPlans",
                columns: new[] { "ProfileId", "WeekStartDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MealPlans_ProfileId_WeekStartDate",
                table: "MealPlans");

            migrationBuilder.CreateIndex(
                name: "IX_MealPlans_ProfileId",
                table: "MealPlans",
                column: "ProfileId");
        }
    }
}
