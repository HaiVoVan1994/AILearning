using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuyTrinhAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGraphTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "graph_entities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    attributes_json = table.Column<string>(type: "text", nullable: false),
                    embedding = table.Column<float[]>(type: "real[]", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_graph_entities", x => x.id);
                    table.ForeignKey(
                        name: "FK_graph_entities_documents_document_id",
                        column: x => x.document_id,
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "graph_relationships",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    attributes_json = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_graph_relationships", x => x.id);
                    table.ForeignKey(
                        name: "FK_graph_relationships_graph_entities_from_entity_id",
                        column: x => x.from_entity_id,
                        principalTable: "graph_entities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_graph_relationships_graph_entities_to_entity_id",
                        column: x => x.to_entity_id,
                        principalTable: "graph_entities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_graph_entities_document_id",
                table: "graph_entities",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ix_graph_relationships_document_id",
                table: "graph_relationships",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "IX_graph_relationships_from_entity_id",
                table: "graph_relationships",
                column: "from_entity_id");

            migrationBuilder.CreateIndex(
                name: "IX_graph_relationships_to_entity_id",
                table: "graph_relationships",
                column: "to_entity_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "graph_relationships");

            migrationBuilder.DropTable(
                name: "graph_entities");
        }
    }
}
