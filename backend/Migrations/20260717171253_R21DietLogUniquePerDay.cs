using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.backend.Migrations
{
    /// <inheritdoc />
    public partial class R21DietLogUniquePerDay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs");

            // R21-B1: antes de criar o índice único, (1) normaliza Date para meia-noite (o writer
            // já grava assim, mas linhas legadas podiam ter hora) e (2) consolida duplicatas por
            // (ProfileId, dia) mantendo a linha com o JSON de entradas MAIS LONGO (heurística de
            // "mais dados") — senão a criação do índice único falharia em bancos com duplicatas.
            migrationBuilder.Sql(@"
                UPDATE ""DietLogs"" SET ""Date"" = date_trunc('day', ""Date"");

                DELETE FROM ""DietLogs""
                WHERE ""Id"" IN (
                    SELECT ""Id"" FROM (
                        SELECT ""Id"",
                               ROW_NUMBER() OVER (
                                   PARTITION BY ""ProfileId"", ""Date""
                                   ORDER BY length(""Entries"") DESC, ""Id"" ASC
                               ) AS rn
                        FROM ""DietLogs""
                    ) ranked
                    WHERE ranked.rn > 1
                );
            ");

            migrationBuilder.CreateIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs",
                columns: new[] { "ProfileId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs");

            migrationBuilder.CreateIndex(
                name: "IX_DietLogs_ProfileId_Date",
                table: "DietLogs",
                columns: new[] { "ProfileId", "Date" });
        }
    }
}
