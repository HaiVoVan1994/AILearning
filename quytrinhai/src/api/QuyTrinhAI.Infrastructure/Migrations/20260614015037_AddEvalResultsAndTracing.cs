using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuyTrinhAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEvalResultsAndTracing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "raw_prompt",
                table: "ai_usage_log",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "raw_response",
                table: "ai_usage_log",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "eval_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    module = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    run_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    case_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    passed = table.Column<bool>(type: "boolean", nullable: false),
                    deterministic_score = table.Column<int>(type: "integer", nullable: false),
                    judge_score = table.Column<int>(type: "integer", nullable: false),
                    failure_reason = table.Column<string>(type: "text", nullable: true),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    run_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_eval_results", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_eval_results_run_id",
                table: "eval_results",
                column: "run_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "eval_results");

            migrationBuilder.DropColumn(
                name: "raw_prompt",
                table: "ai_usage_log");

            migrationBuilder.DropColumn(
                name: "raw_response",
                table: "ai_usage_log");
        }
    }
}
