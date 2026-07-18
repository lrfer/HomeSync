using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.backend.Migrations
{
    /// <inheritdoc />
    public partial class TagsTwoLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TagId",
                table: "ShoppingItems",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Tags",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Name = table.Column<string>(type: "citext", maxLength: 255, nullable: false),
                    ParentId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ProfileId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    Scope = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    UsageFrequency = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tags_Tags_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Tags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingItems_TagId",
                table: "ShoppingItems",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_ParentId",
                table: "Tags",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Profile_Scope_Name_Root",
                table: "Tags",
                columns: new[] { "ProfileId", "Scope", "Name" },
                unique: true,
                filter: "\"ParentId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Profile_Scope_Parent_Name",
                table: "Tags",
                columns: new[] { "ProfileId", "Scope", "ParentId", "Name" },
                unique: true,
                filter: "\"ParentId\" IS NOT NULL");

            // ================= Migração de DADOS (D1/D4) =================
            // Converte o par (ListName, Tags[]) no caminho único de tags. Roda ANTES da FK para
            // que qualquer TagId escrito aqui já esteja validado quando a constraint entrar.
            // Todos os INSERTs usam ON CONFLICT DO NOTHING: os índices únicos parciais já existem
            // neste ponto e bancos com dados reais podem ter variações de caixa do mesmo nome.
            //
            // ⚠️ Todo confronto com Tags."Name" (citext) leva `::citext` explícito no outro lado:
            // no Postgres, `citext = text` resolve para a comparação de TEXT e volta a ser
            // CASE-SENSITIVE. Sem o cast, um item de lista "MERCADO" não reencontrava a tag
            // "Mercado" recém-criada e caía na Geral (verificado num clone do banco de dev).
            migrationBuilder.Sql(@"
                -- 1) Semeia a principal ""Geral"" para todo perfil conhecido (D4): perfis que já
                --    têm itens, o perfil pessoal de cada usuário e o perfil de cada família.
                INSERT INTO ""Tags"" (""Id"", ""Name"", ""ParentId"", ""ProfileId"", ""Scope"", ""UsageFrequency"", ""CreatedAt"")
                SELECT gen_random_uuid()::text, 'Geral', NULL, p.pid, 'shopping', 0, NOW()
                FROM (
                    SELECT DISTINCT ""ProfileId"" AS pid FROM ""ShoppingItems""
                     WHERE ""ProfileId"" IS NOT NULL AND ""ProfileId"" <> ''
                    UNION
                    SELECT ""Id"" FROM ""Users""
                    UNION
                    SELECT ""FamilyId"" FROM ""Users""
                     WHERE ""FamilyId"" IS NOT NULL AND ""FamilyId"" <> ''
                ) p
                ON CONFLICT DO NOTHING;

                -- 2) Cada ListName distinto vira uma tag PRINCIPAL do perfil (D1).
                INSERT INTO ""Tags"" (""Id"", ""Name"", ""ParentId"", ""ProfileId"", ""Scope"", ""UsageFrequency"", ""CreatedAt"")
                SELECT DISTINCT ON (s.""ProfileId"", lower(btrim(s.""ListName"")))
                       gen_random_uuid()::text, btrim(s.""ListName""), NULL, s.""ProfileId"", 'shopping', 0, NOW()
                FROM ""ShoppingItems"" s
                WHERE s.""ProfileId"" IS NOT NULL AND s.""ProfileId"" <> ''
                  AND s.""ListName"" IS NOT NULL AND btrim(s.""ListName"") <> ''
                  AND lower(btrim(s.""ListName"")) <> 'geral'
                ORDER BY s.""ProfileId"", lower(btrim(s.""ListName""))
                ON CONFLICT DO NOTHING;

                -- 3) A PRIMEIRA tag do array vira SUBTAG da principal do item (D2). As demais são
                --    descartadas de propósito — um item pertence a um caminho só (D3).
                INSERT INTO ""Tags"" (""Id"", ""Name"", ""ParentId"", ""ProfileId"", ""Scope"", ""UsageFrequency"", ""CreatedAt"")
                SELECT DISTINCT ON (parent.""Id"", lower(btrim(s.""Tags""[1])))
                       gen_random_uuid()::text, btrim(s.""Tags""[1]), parent.""Id"", s.""ProfileId"", 'shopping', 0, NOW()
                FROM ""ShoppingItems"" s
                JOIN ""Tags"" parent
                  ON parent.""ProfileId"" = s.""ProfileId""
                 AND parent.""Scope"" = 'shopping'
                 AND parent.""ParentId"" IS NULL
                 AND parent.""Name"" = COALESCE(NULLIF(btrim(s.""ListName""), ''), 'Geral')::citext
                WHERE array_length(s.""Tags"", 1) >= 1
                  AND btrim(COALESCE(s.""Tags""[1], '')) <> ''
                  AND lower(btrim(s.""Tags""[1])) <> lower(parent.""Name""::text)
                ORDER BY parent.""Id"", lower(btrim(s.""Tags""[1]))
                ON CONFLICT DO NOTHING;

                -- 4a) Todo item aponta, no mínimo, para a sua principal.
                UPDATE ""ShoppingItems"" s
                SET ""TagId"" = parent.""Id""
                FROM ""Tags"" parent
                WHERE parent.""ProfileId"" = s.""ProfileId""
                  AND parent.""Scope"" = 'shopping'
                  AND parent.""ParentId"" IS NULL
                  AND parent.""Name"" = COALESCE(NULLIF(btrim(s.""ListName""), ''), 'Geral')::citext;


                -- 4b) Quem tem subtag desce um nível (o TagId atual já é o pai).
                UPDATE ""ShoppingItems"" s
                SET ""TagId"" = sub.""Id""
                FROM ""Tags"" sub
                WHERE sub.""ParentId"" = s.""TagId""
                  AND sub.""Scope"" = 'shopping'
                  AND array_length(s.""Tags"", 1) >= 1
                  AND sub.""Name"" = btrim(s.""Tags""[1])::citext;

                -- 4c) Rede de segurança: sobrou item sem caminho (ListName órfão) → cai na Geral.
                UPDATE ""ShoppingItems"" s
                SET ""TagId"" = g.""Id""
                FROM ""Tags"" g
                WHERE s.""TagId"" IS NULL
                  AND s.""ProfileId"" IS NOT NULL AND s.""ProfileId"" <> ''
                  AND g.""ProfileId"" = s.""ProfileId""
                  AND g.""Scope"" = 'shopping'
                  AND g.""ParentId"" IS NULL
                  AND g.""Name"" = 'Geral'::citext;

                -- 5) Registra quantas tags secundárias foram descartadas (auditável na tela de logs).
                INSERT INTO ""SystemLogs"" (""Id"", ""Level"", ""Source"", ""Message"", ""CreatedAt"")
                SELECT gen_random_uuid()::text, 'Info', 'Backend',
                       'Migração TagsTwoLevels: ' || d.total || ' tag(s) secundária(s) descartada(s) — um item pertence a um caminho só (D3).',
                       NOW()
                FROM (
                    SELECT COALESCE(SUM(GREATEST(array_length(""Tags"", 1) - 1, 0)), 0) AS total
                    FROM ""ShoppingItems""
                ) d
                WHERE d.total > 0;
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_ShoppingItems_Tags_TagId",
                table: "ShoppingItems",
                column: "TagId",
                principalTable: "Tags",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShoppingItems_Tags_TagId",
                table: "ShoppingItems");

            migrationBuilder.DropTable(
                name: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_ShoppingItems_TagId",
                table: "ShoppingItems");

            migrationBuilder.DropColumn(
                name: "TagId",
                table: "ShoppingItems");
        }
    }
}
