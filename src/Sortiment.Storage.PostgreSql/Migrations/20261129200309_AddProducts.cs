using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sortiment.Storage.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AddProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_models",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    family_variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    values = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_models", x => x.id);
                    table.ForeignKey(
                        name: "fk_product_models_family_variants_family_variant_id",
                        column: x => x.family_variant_id,
                        principalSchema: "sortiment",
                        principalTable: "family_variants",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "product_model_categories",
                schema: "sortiment",
                columns: table => new
                {
                    product_model_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_model_categories", x => new { x.product_model_id, x.category_id });
                    table.ForeignKey(
                        name: "fk_product_model_categories_categories_category_id",
                        column: x => x.category_id,
                        principalSchema: "sortiment",
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_product_model_categories_product_models_product_model_id",
                        column: x => x.product_model_id,
                        principalSchema: "sortiment",
                        principalTable: "product_models",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "products",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sku = table.Column<string>(type: "text", nullable: false),
                    sku_key = table.Column<string>(type: "text", nullable: false),
                    family_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_model_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    values = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_products", x => x.id);
                    table.ForeignKey(
                        name: "fk_products_families_family_id",
                        column: x => x.family_id,
                        principalSchema: "sortiment",
                        principalTable: "families",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_products_product_models_product_model_id",
                        column: x => x.product_model_id,
                        principalSchema: "sortiment",
                        principalTable: "product_models",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "product_categories",
                schema: "sortiment",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_categories", x => new { x.product_id, x.category_id });
                    table.ForeignKey(
                        name: "fk_product_categories_categories_category_id",
                        column: x => x.category_id,
                        principalSchema: "sortiment",
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_product_categories_products_product_id",
                        column: x => x.product_id,
                        principalSchema: "sortiment",
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_categories_category_id",
                schema: "sortiment",
                table: "product_categories",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_model_categories_category_id",
                schema: "sortiment",
                table: "product_model_categories",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_models_code",
                schema: "sortiment",
                table: "product_models",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_models_family_variant_id",
                schema: "sortiment",
                table: "product_models",
                column: "family_variant_id");

            migrationBuilder.CreateIndex(
                name: "ix_products_family_id",
                schema: "sortiment",
                table: "products",
                column: "family_id");

            migrationBuilder.CreateIndex(
                name: "ix_products_product_model_id",
                schema: "sortiment",
                table: "products",
                column: "product_model_id");

            // Checked when the transaction commits, so a batch can move a SKU from one product to another. EF Core cannot
            // describe deferrable constraints, so the model does not know about it.
            migrationBuilder.Sql(
                "ALTER TABLE sortiment.products ADD CONSTRAINT uq_products_sku_key UNIQUE (sku_key) DEFERRABLE INITIALLY DEFERRED;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_categories",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "product_model_categories",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "products",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "product_models",
                schema: "sortiment");
        }
    }
}
