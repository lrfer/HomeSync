using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.backend.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PurchaseRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    ProfileId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    PurchasedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ScopeTagId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ScopeName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    FinishedByUserId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    FinishedByUserName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Items = table.Column<string>(type: "text", nullable: false),
                    TotalSpent = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseRecords", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRecords_ProfileId_PurchasedAt",
                table: "PurchaseRecords",
                columns: new[] { "ProfileId", "PurchasedAt" });

            // Backfill: até aqui, "gastos" era lido dos ShoppingItems marcados. Sem converter o
            // que já existe, a aba Gastos apareceria VAZIA logo após o deploy — o histórico do
            // usuário sumiria da tela (D10: nunca sobrescrever destrutivamente).
            //
            // Um registro por (perfil, dia): é a granularidade que os dados antigos permitem —
            // não há como saber quais itens saíram na mesma ida ao mercado. Daqui em diante cada
            // finalização gera o seu próprio registro (D9).
            //
            // As chaves do JSON são PascalCase de propósito: o System.Text.Json desserializa de
            // forma CASE-SENSITIVE por padrão, então "name" em vez de "Name" produziria itens com
            // todos os campos zerados, sem erro nenhum.
            migrationBuilder.Sql(@"
                INSERT INTO ""PurchaseRecords""
                    (""Id"", ""ProfileId"", ""PurchasedAt"", ""ScopeTagId"", ""ScopeName"",
                     ""FinishedByUserId"", ""FinishedByUserName"", ""Items"", ""TotalSpent"")
                SELECT gen_random_uuid()::text,
                       g.""ProfileId"",
                       g.dia,
                       NULL,
                       'Geral',
                       NULL,
                       NULL,
                       g.itens::text,
                       g.total
                FROM (
                    SELECT s.""ProfileId"",
                           date_trunc('day', s.""CheckedAt"") AS dia,
                           json_agg(json_build_object(
                               'Name', s.""Name"",
                               'Quantity', s.""Quantity"",
                               'Unit', s.""Unit"",
                               'Price', s.""Price"",
                               'WasPlanned', true,
                               'SourceShoppingItemId', s.""Id""
                           )) AS itens,
                           COALESCE(SUM(COALESCE(s.""Price"", 0) * s.""Quantity""), 0) AS total
                    FROM ""ShoppingItems"" s
                    WHERE s.""IsChecked"" = true
                      AND s.""CheckedAt"" IS NOT NULL
                      AND s.""ProfileId"" IS NOT NULL AND s.""ProfileId"" <> ''
                    GROUP BY s.""ProfileId"", date_trunc('day', s.""CheckedAt"")
                ) g;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PurchaseRecords");
        }
    }
}
