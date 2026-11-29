using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sortiment.Storage.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class InitialDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sortiment");

            migrationBuilder.CreateTable(
                name: "asset_families",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    allowed_media_types = table.Column<List<string>>(type: "text[]", nullable: false),
                    max_file_size = table.Column<long>(type: "bigint", nullable: true),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_asset_families", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "category_trees",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_category_trees", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "channels",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    locales = table.Column<List<string>>(type: "text[]", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_channels", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "families",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_families", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "attributes",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<int>(type: "integer", nullable: false),
                    is_localizable = table.Column<bool>(type: "boolean", nullable: false),
                    is_scopable = table.Column<bool>(type: "boolean", nullable: false),
                    settings = table.Column<string>(type: "jsonb", nullable: false),
                    asset_family_id = table.Column<Guid>(type: "uuid", nullable: true),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attributes", x => x.id);
                    table.ForeignKey(
                        name: "fk_attributes_asset_families_asset_family_id",
                        column: x => x.asset_family_id,
                        principalSchema: "sortiment",
                        principalTable: "asset_families",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "categories",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tree_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categories", x => x.id);
                    table.ForeignKey(
                        name: "fk_categories_categories_parent_id",
                        column: x => x.parent_id,
                        principalSchema: "sortiment",
                        principalTable: "categories",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_categories_category_trees_tree_id",
                        column: x => x.tree_id,
                        principalSchema: "sortiment",
                        principalTable: "category_trees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "family_variants",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    family_id = table.Column<Guid>(type: "uuid", nullable: false),
                    axes = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    variant_attributes = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_family_variants", x => x.id);
                    table.ForeignKey(
                        name: "fk_family_variants_families_family_id",
                        column: x => x.family_id,
                        principalSchema: "sortiment",
                        principalTable: "families",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "attribute_options",
                schema: "sortiment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    attribute_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    labels = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attribute_options", x => x.id);
                    table.ForeignKey(
                        name: "fk_attribute_options_attributes_attribute_id",
                        column: x => x.attribute_id,
                        principalSchema: "sortiment",
                        principalTable: "attributes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "family_attributes",
                schema: "sortiment",
                columns: table => new
                {
                    family_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attribute_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_family_attributes", x => new { x.family_id, x.attribute_id });
                    table.ForeignKey(
                        name: "fk_family_attributes_attributes_attribute_id",
                        column: x => x.attribute_id,
                        principalSchema: "sortiment",
                        principalTable: "attributes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_family_attributes_families_family_id",
                        column: x => x.family_id,
                        principalSchema: "sortiment",
                        principalTable: "families",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "family_requirements",
                schema: "sortiment",
                columns: table => new
                {
                    family_id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attribute_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_family_requirements", x => new { x.family_id, x.channel_id, x.attribute_id });
                    table.ForeignKey(
                        name: "fk_family_requirements_attributes_attribute_id",
                        column: x => x.attribute_id,
                        principalSchema: "sortiment",
                        principalTable: "attributes",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_family_requirements_channels_channel_id",
                        column: x => x.channel_id,
                        principalSchema: "sortiment",
                        principalTable: "channels",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "fk_family_requirements_families_family_id",
                        column: x => x.family_id,
                        principalSchema: "sortiment",
                        principalTable: "families",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_asset_families_code",
                schema: "sortiment",
                table: "asset_families",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attribute_options_attribute_id_code",
                schema: "sortiment",
                table: "attribute_options",
                columns: new[] { "attribute_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attributes_asset_family_id",
                schema: "sortiment",
                table: "attributes",
                column: "asset_family_id");

            migrationBuilder.CreateIndex(
                name: "ix_attributes_code",
                schema: "sortiment",
                table: "attributes",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categories_code",
                schema: "sortiment",
                table: "categories",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_categories_parent_id",
                schema: "sortiment",
                table: "categories",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_categories_tree_id",
                schema: "sortiment",
                table: "categories",
                column: "tree_id");

            migrationBuilder.CreateIndex(
                name: "ix_category_trees_code",
                schema: "sortiment",
                table: "category_trees",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_channels_code",
                schema: "sortiment",
                table: "channels",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_families_code",
                schema: "sortiment",
                table: "families",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_family_attributes_attribute_id",
                schema: "sortiment",
                table: "family_attributes",
                column: "attribute_id");

            migrationBuilder.CreateIndex(
                name: "ix_family_requirements_attribute_id",
                schema: "sortiment",
                table: "family_requirements",
                column: "attribute_id");

            migrationBuilder.CreateIndex(
                name: "ix_family_requirements_channel_id",
                schema: "sortiment",
                table: "family_requirements",
                column: "channel_id");

            migrationBuilder.CreateIndex(
                name: "ix_family_variants_code",
                schema: "sortiment",
                table: "family_variants",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_family_variants_family_id",
                schema: "sortiment",
                table: "family_variants",
                column: "family_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attribute_options",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "categories",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "family_attributes",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "family_requirements",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "family_variants",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "category_trees",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "attributes",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "channels",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "families",
                schema: "sortiment");

            migrationBuilder.DropTable(
                name: "asset_families",
                schema: "sortiment");
        }
    }
}
