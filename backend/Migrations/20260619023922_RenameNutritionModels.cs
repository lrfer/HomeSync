using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeSync.Api.Migrations
{
    /// <inheritdoc />
    public partial class RenameNutritionModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop FKs before renaming tables
            migrationBuilder.DropForeignKey(
                name: "FK_ProdutosComerciais_IngredientesBases_IngredienteBaseId",
                table: "ProdutosComerciais");
            migrationBuilder.DropForeignKey(
                name: "FK_Sinonimos_IngredientesBases_IngredienteBaseId",
                table: "Sinonimos");

            // Drop indexes before renaming
            migrationBuilder.DropIndex(name: "IX_IngredientesBases_Name", table: "IngredientesBases");
            migrationBuilder.DropIndex(name: "IX_ProdutosComerciais_Barcode", table: "ProdutosComerciais");
            migrationBuilder.DropIndex(name: "IX_ProdutosComerciais_IngredienteBaseId", table: "ProdutosComerciais");
            migrationBuilder.DropIndex(name: "IX_Sinonimos_Termo", table: "Sinonimos");
            migrationBuilder.DropIndex(name: "IX_Sinonimos_IngredienteBaseId", table: "Sinonimos");

            // Rename IngredientesBases → BaseIngredients and its columns
            migrationBuilder.RenameTable(name: "IngredientesBases", newName: "BaseIngredients");
            migrationBuilder.RenameColumn(name: "FrequenciaUso", table: "BaseIngredients", newName: "UsageFrequency");
            migrationBuilder.RenameColumn(name: "UnidadePadrao", table: "BaseIngredients", newName: "DefaultUnit");

            // Rename ProdutosComerciais → CommercialProducts and its columns
            migrationBuilder.RenameTable(name: "ProdutosComerciais", newName: "CommercialProducts");
            migrationBuilder.RenameColumn(name: "IngredienteBaseId", table: "CommercialProducts", newName: "BaseIngredientId");

            // Rename Sinonimos → Synonyms and its columns
            migrationBuilder.RenameTable(name: "Sinonimos", newName: "Synonyms");
            migrationBuilder.RenameColumn(name: "Termo", table: "Synonyms", newName: "Term");
            migrationBuilder.RenameColumn(name: "IngredienteBaseId", table: "Synonyms", newName: "BaseIngredientId");

            // Recreate indexes with new names
            migrationBuilder.CreateIndex(
                name: "IX_BaseIngredients_Name",
                table: "BaseIngredients",
                column: "Name",
                unique: true);
            migrationBuilder.CreateIndex(
                name: "IX_CommercialProducts_Barcode",
                table: "CommercialProducts",
                column: "Barcode",
                unique: true);
            migrationBuilder.CreateIndex(
                name: "IX_CommercialProducts_BaseIngredientId",
                table: "CommercialProducts",
                column: "BaseIngredientId");
            migrationBuilder.CreateIndex(
                name: "IX_Synonyms_Term",
                table: "Synonyms",
                column: "Term");
            migrationBuilder.CreateIndex(
                name: "IX_Synonyms_BaseIngredientId",
                table: "Synonyms",
                column: "BaseIngredientId");

            // Recreate FKs with new names
            migrationBuilder.AddForeignKey(
                name: "FK_CommercialProducts_BaseIngredients_BaseIngredientId",
                table: "CommercialProducts",
                column: "BaseIngredientId",
                principalTable: "BaseIngredients",
                principalColumn: "Id");
            migrationBuilder.AddForeignKey(
                name: "FK_Synonyms_BaseIngredients_BaseIngredientId",
                table: "Synonyms",
                column: "BaseIngredientId",
                principalTable: "BaseIngredients",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CommercialProducts_BaseIngredients_BaseIngredientId",
                table: "CommercialProducts");
            migrationBuilder.DropForeignKey(
                name: "FK_Synonyms_BaseIngredients_BaseIngredientId",
                table: "Synonyms");

            migrationBuilder.DropIndex(name: "IX_BaseIngredients_Name", table: "BaseIngredients");
            migrationBuilder.DropIndex(name: "IX_CommercialProducts_Barcode", table: "CommercialProducts");
            migrationBuilder.DropIndex(name: "IX_CommercialProducts_BaseIngredientId", table: "CommercialProducts");
            migrationBuilder.DropIndex(name: "IX_Synonyms_Term", table: "Synonyms");
            migrationBuilder.DropIndex(name: "IX_Synonyms_BaseIngredientId", table: "Synonyms");

            migrationBuilder.RenameTable(name: "Synonyms", newName: "Sinonimos");
            migrationBuilder.RenameColumn(name: "Term", table: "Sinonimos", newName: "Termo");
            migrationBuilder.RenameColumn(name: "BaseIngredientId", table: "Sinonimos", newName: "IngredienteBaseId");

            migrationBuilder.RenameTable(name: "CommercialProducts", newName: "ProdutosComerciais");
            migrationBuilder.RenameColumn(name: "BaseIngredientId", table: "ProdutosComerciais", newName: "IngredienteBaseId");

            migrationBuilder.RenameTable(name: "BaseIngredients", newName: "IngredientesBases");
            migrationBuilder.RenameColumn(name: "UsageFrequency", table: "IngredientesBases", newName: "FrequenciaUso");
            migrationBuilder.RenameColumn(name: "DefaultUnit", table: "IngredientesBases", newName: "UnidadePadrao");

            migrationBuilder.CreateIndex(
                name: "IX_IngredientesBases_Name",
                table: "IngredientesBases",
                column: "Name",
                unique: true);
            migrationBuilder.CreateIndex(
                name: "IX_ProdutosComerciais_Barcode",
                table: "ProdutosComerciais",
                column: "Barcode",
                unique: true);
            migrationBuilder.CreateIndex(
                name: "IX_ProdutosComerciais_IngredienteBaseId",
                table: "ProdutosComerciais",
                column: "IngredienteBaseId");
            migrationBuilder.CreateIndex(
                name: "IX_Sinonimos_Termo",
                table: "Sinonimos",
                column: "Termo");
            migrationBuilder.CreateIndex(
                name: "IX_Sinonimos_IngredienteBaseId",
                table: "Sinonimos",
                column: "IngredienteBaseId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProdutosComerciais_IngredientesBases_IngredienteBaseId",
                table: "ProdutosComerciais",
                column: "IngredienteBaseId",
                principalTable: "IngredientesBases",
                principalColumn: "Id");
            migrationBuilder.AddForeignKey(
                name: "FK_Sinonimos_IngredientesBases_IngredienteBaseId",
                table: "Sinonimos",
                column: "IngredienteBaseId",
                principalTable: "IngredientesBases",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
