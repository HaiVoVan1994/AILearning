using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuyTrinhAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantIdToAllTables : Migration
    {
        /// <inheritdoc />
        // Must match the dev tenant seeded in the AddTenants migration.
        private static readonly Guid DevTenantId = new("11111111-1111-1111-1111-111111111111");

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "vendors",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "support_tickets",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "purchase_orders",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "procurement_invoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "memory_entries",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "documents",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "conversations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "ai_usage_log",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Backfill all existing rows to the dev tenant.
            var devId = DevTenantId.ToString();
            foreach (var table in new[] { "vendors", "support_tickets", "purchase_orders",
                "procurement_invoices", "memory_entries", "documents", "conversations", "ai_usage_log" })
            {
                migrationBuilder.Sql($"UPDATE {table} SET tenant_id = '{devId}' WHERE tenant_id = '00000000-0000-0000-0000-000000000000'");
            }

            migrationBuilder.CreateIndex(
                name: "ix_vendors_tenant_id",
                table: "vendors",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_support_tickets_tenant_id",
                table: "support_tickets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_purchase_orders_tenant_id",
                table: "purchase_orders",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_procurement_invoices_tenant_id",
                table: "procurement_invoices",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_memory_entries_tenant_id",
                table: "memory_entries",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_documents_tenant_id",
                table: "documents",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_conversations_tenant_id",
                table: "conversations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_usage_log_tenant_id",
                table: "ai_usage_log",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_vendors_tenant_id",
                table: "vendors");

            migrationBuilder.DropIndex(
                name: "ix_support_tickets_tenant_id",
                table: "support_tickets");

            migrationBuilder.DropIndex(
                name: "ix_purchase_orders_tenant_id",
                table: "purchase_orders");

            migrationBuilder.DropIndex(
                name: "ix_procurement_invoices_tenant_id",
                table: "procurement_invoices");

            migrationBuilder.DropIndex(
                name: "ix_memory_entries_tenant_id",
                table: "memory_entries");

            migrationBuilder.DropIndex(
                name: "ix_documents_tenant_id",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "ix_conversations_tenant_id",
                table: "conversations");

            migrationBuilder.DropIndex(
                name: "ix_ai_usage_log_tenant_id",
                table: "ai_usage_log");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "vendors");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "support_tickets");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "purchase_orders");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "procurement_invoices");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "memory_entries");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "ai_usage_log");
        }
    }
}
