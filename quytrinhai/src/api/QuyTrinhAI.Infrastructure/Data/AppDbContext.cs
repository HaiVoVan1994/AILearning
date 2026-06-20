using Microsoft.EntityFrameworkCore;
using QuyTrinhAI.Core.Models;

namespace QuyTrinhAI.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MemoryEntry> MemoryEntries => Set<MemoryEntry>();
    public DbSet<EvalResult> EvalResults => Set<EvalResult>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<ProcurementInvoice> ProcurementInvoices => Set<ProcurementInvoice>();
    public DbSet<ProcurementInvoiceLineItem> ProcurementInvoiceLineItems => Set<ProcurementInvoiceLineItem>();
    public DbSet<GraphEntity> GraphEntities => Set<GraphEntity>();
    public DbSet<GraphRelationship> GraphRelationships => Set<GraphRelationship>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AiUsageLog>(e =>
        {
            e.ToTable("ai_usage_log");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.Module).HasColumnName("module").HasMaxLength(100).IsRequired();
            e.Property(x => x.Model).HasColumnName("model").HasMaxLength(100).IsRequired();
            e.Property(x => x.InputTokens).HasColumnName("input_tokens");
            e.Property(x => x.OutputTokens).HasColumnName("output_tokens");
            e.Property(x => x.RawPrompt).HasColumnName("raw_prompt");
            e.Property(x => x.RawResponse).HasColumnName("raw_response");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_ai_usage_log_tenant_id");
        });

        modelBuilder.Entity<Document>(e =>
        {
            e.ToTable("documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(500).IsRequired();
            e.Property(x => x.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
            e.Property(x => x.FileSizeBytes).HasColumnName("file_size_bytes");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.VendorId).HasColumnName("vendor_id");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_documents_tenant_id");
            e.HasMany(x => x.Chunks)
             .WithOne(x => x.Document)
             .HasForeignKey(x => x.DocumentId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Vendor)
             .WithMany(x => x.Contracts)
             .HasForeignKey(x => x.VendorId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DocumentChunk>(e =>
        {
            e.ToTable("document_chunks");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.DocumentId).HasColumnName("document_id");
            e.Property(x => x.ChunkIndex).HasColumnName("chunk_index");
            e.Property(x => x.Content).HasColumnName("content").IsRequired();
            // Stored as PostgreSQL float4[] (single-precision array) — native EF Core mapping
            e.Property(x => x.Embedding)
             .HasColumnName("embedding")
             .HasColumnType("real[]");
            e.HasIndex(x => x.DocumentId)
             .HasDatabaseName("ix_document_chunks_document_id");
        });

        modelBuilder.Entity<Conversation>(e =>
        {
            e.ToTable("conversations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasMany(x => x.Messages)
             .WithOne(x => x.Conversation)
             .HasForeignKey(x => x.ConversationId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_conversations_user_id");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_conversations_tenant_id");
        });

        modelBuilder.Entity<Message>(e =>
        {
            e.ToTable("messages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ConversationId).HasColumnName("conversation_id");
            e.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
            e.Property(x => x.Content).HasColumnName("content").IsRequired();
            e.Property(x => x.InputTokens).HasColumnName("input_tokens");
            e.Property(x => x.OutputTokens).HasColumnName("output_tokens");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.ConversationId).HasDatabaseName("ix_messages_conversation_id");
        });

        modelBuilder.Entity<MemoryEntry>(e =>
        {
            e.ToTable("memory_entries");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.Content).HasColumnName("content").IsRequired();
            e.Property(x => x.Embedding).HasColumnName("embedding").HasColumnType("real[]");
            e.Property(x => x.SourceDocumentId).HasColumnName("source_document_id");
            e.Property(x => x.SourceDocumentName).HasColumnName("source_document_name").HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_memory_entries_user_id");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_memory_entries_tenant_id");
        });

        modelBuilder.Entity<EvalResult>(e =>
        {
            e.ToTable("eval_results");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Module).HasColumnName("module").HasMaxLength(100).IsRequired();
            e.Property(x => x.RunId).HasColumnName("run_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.CaseId).HasColumnName("case_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").HasMaxLength(500);
            e.Property(x => x.Passed).HasColumnName("passed");
            e.Property(x => x.DeterministicScore).HasColumnName("deterministic_score");
            e.Property(x => x.JudgeScore).HasColumnName("judge_score");
            e.Property(x => x.FailureReason).HasColumnName("failure_reason");
            e.Property(x => x.Model).HasColumnName("model").HasMaxLength(100);
            e.Property(x => x.PromptVersion).HasColumnName("prompt_version").HasMaxLength(50);
            e.Property(x => x.RunAt).HasColumnName("run_at");
            e.HasIndex(x => x.RunId).HasDatabaseName("ix_eval_results_run_id");
        });

        modelBuilder.Entity<Tenant>(e =>
        {
            e.ToTable("tenants");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasMany(x => x.Users)
             .WithOne(x => x.Tenant)
             .HasForeignKey(x => x.TenantId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(256).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Email).IsUnique().HasDatabaseName("ix_users_email");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_users_tenant_id");
        });

        modelBuilder.Entity<SupportTicket>(e =>
        {
            e.ToTable("support_tickets");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.CustomerName).HasColumnName("customer_name").HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasColumnName("message").IsRequired();
            e.Property(x => x.Category).HasColumnName("category").HasMaxLength(50).IsRequired();
            e.Property(x => x.Priority).HasColumnName("priority").HasMaxLength(20).IsRequired();
            e.Property(x => x.Confidence).HasColumnName("confidence");
            e.Property(x => x.SuggestedResponse).HasColumnName("suggested_response").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
            e.Property(x => x.FinalResponse).HasColumnName("final_response");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.ResolvedAt).HasColumnName("resolved_at");
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_support_tickets_user_id");
            e.HasIndex(x => x.Status).HasDatabaseName("ix_support_tickets_status");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_support_tickets_tenant_id");
        });

        modelBuilder.Entity<Vendor>(e =>
        {
            e.ToTable("vendors");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(256);
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(50);
            e.Property(x => x.Category).HasColumnName("category").HasMaxLength(50).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_vendors_user_id");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_vendors_tenant_id");
        });

        modelBuilder.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("purchase_orders");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.VendorId).HasColumnName("vendor_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.PoNumber).HasColumnName("po_number").HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").IsRequired();
            e.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
            e.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(10).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
            e.Property(x => x.IssuedAt).HasColumnName("issued_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Vendor)
             .WithMany(x => x.PurchaseOrders)
             .HasForeignKey(x => x.VendorId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.VendorId).HasDatabaseName("ix_purchase_orders_vendor_id");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_purchase_orders_tenant_id");
        });

        modelBuilder.Entity<ProcurementInvoice>(e =>
        {
            e.ToTable("procurement_invoices");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TenantId).HasColumnName("tenant_id");
            e.Property(x => x.VendorId).HasColumnName("vendor_id");
            e.Property(x => x.PurchaseOrderId).HasColumnName("purchase_order_id");
            e.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(500).IsRequired();
            e.Property(x => x.VendorNameExtracted).HasColumnName("vendor_name_extracted").HasMaxLength(200);
            e.Property(x => x.InvoiceNumber).HasColumnName("invoice_number").HasMaxLength(100);
            e.Property(x => x.InvoiceDate).HasColumnName("invoice_date");
            e.Property(x => x.DueDate).HasColumnName("due_date");
            e.Property(x => x.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasColumnName("tax_amount").HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
            e.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(10);
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
            e.Property(x => x.MatchNotes).HasColumnName("match_notes");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Vendor)
             .WithMany(x => x.Invoices)
             .HasForeignKey(x => x.VendorId)
             .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.PurchaseOrder)
             .WithMany(x => x.Invoices)
             .HasForeignKey(x => x.PurchaseOrderId)
             .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.VendorId).HasDatabaseName("ix_procurement_invoices_vendor_id");
            e.HasIndex(x => x.UserId).HasDatabaseName("ix_procurement_invoices_user_id");
            e.HasIndex(x => x.TenantId).HasDatabaseName("ix_procurement_invoices_tenant_id");
        });

        modelBuilder.Entity<ProcurementInvoiceLineItem>(e =>
        {
            e.ToTable("procurement_invoice_line_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.InvoiceId).HasColumnName("invoice_id");
            e.Property(x => x.Description).HasColumnName("description").IsRequired();
            e.Property(x => x.Quantity).HasColumnName("quantity").HasPrecision(18, 4);
            e.Property(x => x.UnitPrice).HasColumnName("unit_price").HasPrecision(18, 2);
            e.Property(x => x.Total).HasColumnName("total").HasPrecision(18, 2);
            e.HasOne(x => x.Invoice)
             .WithMany(x => x.LineItems)
             .HasForeignKey(x => x.InvoiceId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.InvoiceId).HasDatabaseName("ix_procurement_invoice_line_items_invoice_id");
        });

        modelBuilder.Entity<GraphEntity>(e =>
        {
            e.ToTable("graph_entities");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.DocumentId).HasColumnName("document_id");
            e.Property(x => x.EntityType).HasColumnName("entity_type").HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.AttributesJson).HasColumnName("attributes_json").IsRequired();
            e.Property(x => x.Embedding).HasColumnName("embedding").HasColumnType("real[]");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Document)
             .WithMany()
             .HasForeignKey(x => x.DocumentId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.DocumentId).HasDatabaseName("ix_graph_entities_document_id");
        });

        modelBuilder.Entity<GraphRelationship>(e =>
        {
            e.ToTable("graph_relationships");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.DocumentId).HasColumnName("document_id");
            e.Property(x => x.FromEntityId).HasColumnName("from_entity_id");
            e.Property(x => x.ToEntityId).HasColumnName("to_entity_id");
            e.Property(x => x.RelationshipType).HasColumnName("relationship_type").HasMaxLength(50).IsRequired();
            e.Property(x => x.AttributesJson).HasColumnName("attributes_json").IsRequired();
            e.HasOne(x => x.FromEntity)
             .WithMany()
             .HasForeignKey(x => x.FromEntityId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ToEntity)
             .WithMany()
             .HasForeignKey(x => x.ToEntityId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.DocumentId).HasDatabaseName("ix_graph_relationships_document_id");
        });
    }
}
