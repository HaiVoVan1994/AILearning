using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;
using QuyTrinhAI.AI.Services;
using QuyTrinhAI.Api;
using QuyTrinhAI.Core;
using QuyTrinhAI.Core.DTOs;
using QuyTrinhAI.Core.Interfaces;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

// Registered as scoped — one instance per request, populated from JWT claims by middleware below.
// TenantContext (concrete) exposes setters; ITenantContext (interface) exposes read-only properties.

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// Load .env.local from project root (walk up from bin)
var envFile = FindEnvFile(".env.local");
if (envFile != null) LoadDotEnv(envFile);

// JWT configuration
var jwtSecret = Environment.GetEnvironmentVariable("JWT_SECRET")
    ?? throw new InvalidOperationException("JWT_SECRET env var is required. Set it in .env.local");
var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? "quytrinhai-dev";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? "quytrinhai-api";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
        };
    });

builder.Services.AddAuthorization();

// EF Core + Postgres
var rawConnStr = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DATABASE_URL env var is required. Set it in .env.local");

var connectionString = ParsePostgresUri(rawConnStr);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(connectionString));

// Ollama HTTP client
var ollamaBaseUrl = Environment.GetEnvironmentVariable("OLLAMA_BASE_URL") ?? "http://localhost:11434";
builder.Services.AddHttpClient("ollama", c =>
{
    c.BaseAddress = new Uri(ollamaBaseUrl);
    c.Timeout = TimeSpan.FromMinutes(5);
});

builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

builder.Services.AddScoped<ILlmService, OllamaService>();
builder.Services.AddScoped<IEmbeddingService, OllamaEmbeddingService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IMemoryService, MemoryService>();
builder.Services.AddScoped<RagService>();
builder.Services.AddScoped<KpiEvaluationService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<HrScreeningService>();
builder.Services.AddScoped<ContractService>();
builder.Services.AddScoped<ContractQAService>();
builder.Services.AddScoped<GraphRagService>();
builder.Services.AddScoped<ResearchAgentService>();
builder.Services.AddScoped<SupportTriageService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<InvoiceMatchService>();
builder.Services.AddScoped<VendorRiskService>();

// Allow larger multipart uploads (20 MB)
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 20 * 1024 * 1024);

// CORS — allow Vite dev server
builder.Services.AddCors(opt => opt.AddDefaultPolicy(p =>
    p.WithOrigins("http://localhost:5173", "http://localhost:3000")
     .AllowAnyHeader()
     .AllowAnyMethod()));

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Populate TenantContext from JWT claims — runs after authentication so claims are resolved.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true)
    {
        var tc = ctx.RequestServices.GetRequiredService<TenantContext>();
        tc.UserId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? ctx.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                    ?? "";
        var tenantClaim = ctx.User.FindFirstValue("tenant_id");
        if (tenantClaim != null && Guid.TryParse(tenantClaim, out var tenantId))
            tc.TenantId = tenantId;
    }
    await next();
});

InputGuard.UseClassifier = builder.Configuration.GetValue<bool>("InputGuard:UseClassifier", false);

// POST /api/auth/register
app.MapPost("/api/auth/register", async (
    RegisterRequest req,
    AuthService authService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { type = "validation_error", message = "Email and password are required." });
    if (req.Password.Length < 8)
        return Results.BadRequest(new { type = "validation_error", message = "Password must be at least 8 characters." });
    if (string.IsNullOrWhiteSpace(req.CompanyName))
        return Results.BadRequest(new { type = "validation_error", message = "Company name is required." });

    var (user, error) = await authService.RegisterAsync(req.Email, req.Password, req.CompanyName, ct);
    if (user is null)
        return Results.Conflict(new { type = "conflict", message = error });

    var token = AuthService.GenerateToken(user, jwtSecret, jwtIssuer, jwtAudience);
    return Results.Ok(new TokenResponse(token, user.Email, user.Id.ToString(), user.TenantId.ToString()));
});

// POST /api/auth/login
app.MapPost("/api/auth/login", async (
    LoginRequest req,
    AuthService authService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
        return Results.BadRequest(new { type = "validation_error", message = "Email and password are required." });

    var user = await authService.LoginAsync(req.Email, req.Password, ct);
    if (user is null)
        return Results.Unauthorized();

    var token = AuthService.GenerateToken(user, jwtSecret, jwtIssuer, jwtAudience);
    return Results.Ok(new TokenResponse(token, user.Email, user.Id.ToString(), user.TenantId.ToString()));
});

// Health check
app.MapGet("/health", () => Results.Ok(new { status = "ok", timestamp = DateTime.UtcNow }));

// POST /api/chat/stream
app.MapPost("/api/chat/stream", async (
    ChatRequest req,
    ILlmService llm,
    AppDbContext db,
    IHttpClientFactory httpFactory,
    ITenantContext tenantContext,
    HttpContext ctx,
    CancellationToken ct) =>
{
    string sanitizedMessage;
    try { sanitizedMessage = await InputGuard.SanitizeAsync(req.Message, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    var userId = tenantContext.UserId;
    const string module = "chat";

    // Load conversation history from DB if conversationId is provided
    List<MessageDto> history = [];
    Conversation? conversation = null;

    if (req.ConversationId is not null && Guid.TryParse(req.ConversationId, out var convId))
    {
        conversation = await db.Conversations.FindAsync([convId], ct);
        if (conversation is not null)
        {
            var dbMessages = await db.Messages
                .Where(m => m.ConversationId == convId)
                .OrderBy(m => m.CreatedAt)
                .ToListAsync(ct);
            history = dbMessages.Select(m => new MessageDto(m.Role, m.Content)).ToList();
        }
    }

    // Persist the user message before streaming starts
    if (conversation is not null)
    {
        db.Messages.Add(new Message
        {
            ConversationId = conversation.Id,
            Role = "user",
            Content = sanitizedMessage,
        });
        await db.SaveChangesAsync(ct);
    }

    // Stream tokens to the client while collecting the full response text
    var fullResponse = new StringBuilder();
    int inputTokens = 0, outputTokens = 0;

    try
    {
        var stream = history.Count > 0
            ? llm.StreamChatWithHistoryAsync(history, sanitizedMessage, userId, module, ct)
            : llm.StreamChatAsync(sanitizedMessage, userId, module, ct);

        await foreach (var evt in stream)
        {
            if (evt is TokenEvent t) fullResponse.Append(t.Text);
            if (evt is DoneEvent d) { inputTokens = d.Usage.InputTokens; outputTokens = d.Usage.OutputTokens; }
            await WriteEventAsync(ctx, evt, ct);
        }
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }

    // Persist the assistant response after streaming completes
    if (conversation is not null && fullResponse.Length > 0)
    {
        db.Messages.Add(new Message
        {
            ConversationId = conversation.Id,
            Role = "assistant",
            Content = fullResponse.ToString(),
            InputTokens = inputTokens,
            OutputTokens = outputTokens,
        });
        conversation.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}).RequireAuthorization();

// POST /api/chat/conversations — create a new conversation
app.MapPost("/api/chat/conversations", async (
    CreateConversationRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var title = req.FirstMessage.Length > 100 ? req.FirstMessage[..100] : req.FirstMessage;
    var conv = new Conversation { TenantId = tenantContext.TenantId, UserId = tenantContext.UserId, Title = title };
    db.Conversations.Add(conv);
    await db.SaveChangesAsync(ct);
    return Results.Ok(new ConversationResponse(conv.Id, conv.Title, conv.CreatedAt, conv.UpdatedAt));
}).RequireAuthorization();

// GET /api/chat/conversations — list conversations newest-first
app.MapGet("/api/chat/conversations", async (AppDbContext db, ITenantContext tenantContext, CancellationToken ct) =>
{
    var convs = await db.Conversations
        .Where(c => c.TenantId == tenantContext.TenantId)
        .OrderByDescending(c => c.UpdatedAt)
        .Select(c => new ConversationResponse(c.Id, c.Title, c.CreatedAt, c.UpdatedAt))
        .ToListAsync(ct);
    return Results.Ok(convs);
}).RequireAuthorization();

// GET /api/chat/conversations/{id}/messages — get all messages for a conversation
app.MapGet("/api/chat/conversations/{id:guid}/messages", async (
    Guid id,
    AppDbContext db,
    CancellationToken ct) =>
{
    var msgs = await db.Messages
        .Where(m => m.ConversationId == id)
        .OrderBy(m => m.CreatedAt)
        .Select(m => new MessageResponse(m.Id, m.Role, m.Content, m.InputTokens, m.OutputTokens, m.CreatedAt))
        .ToListAsync(ct);
    return Results.Ok(msgs);
}).RequireAuthorization();

// POST /api/documents/upload
app.MapPost("/api/documents/upload", async (
    IFormFile file,
    IDocumentService documentService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    try
    {
        var doc = await documentService.UploadAsync(file, tenantContext.UserId, ct);
        return Results.Ok(new DocumentResponse(
            doc.Id, doc.FileName, doc.ContentType,
            doc.FileSizeBytes, doc.CreatedAt,
            doc.Chunks.Count));
    }
    catch (NotSupportedException ex)
    {
        return Results.BadRequest(new { type = "validation_error", message = ex.Message });
    }
})
.DisableAntiforgery()
.RequireAuthorization();

// GET /api/documents
app.MapGet("/api/documents", async (
    IDocumentService documentService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var docs = await documentService.GetAllAsync(tenantContext.UserId, ct);
    return Results.Ok(docs.Select(d => new DocumentResponse(
        d.Id, d.FileName, d.ContentType, d.FileSizeBytes, d.CreatedAt, 0)));
}).RequireAuthorization();

// POST /api/documents/qa/stream
app.MapPost("/api/documents/qa/stream", async (
    DocumentQARequest req,
    RagService ragService,
    IHttpClientFactory httpFactory,
    ITenantContext tenantContext,
    HttpContext ctx,
    CancellationToken ct) =>
{
    string sanitizedQuestion;
    try { sanitizedQuestion = await InputGuard.SanitizeAsync(req.Question, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    const string module = "document-qa";

    try
    {
        await foreach (var evt in ragService.StreamAnswerAsync(req.DocumentId, sanitizedQuestion, tenantContext.UserId, module, ct))
        {
            await WriteEventAsync(ctx, evt, ct);
        }
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// POST /api/kpi/evaluate — structured output: LLM computes everything itself, returns JSON
app.MapPost("/api/kpi/evaluate", async (
    KpiEvaluationRequest req,
    KpiEvaluationService kpiService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    try
    {
        var result = await kpiService.EvaluateAsync(req, tenantContext.UserId, ct);
        var guardError = ValidateKpiResult(result);
        if (guardError is not null) return guardError;
        return Results.Ok(result);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).RequireAuthorization();

// POST /api/kpi/evaluate-with-tools — tool use: LLM calls calculate_kpi_score for each KPI,
// C# executes the math precisely, LLM writes the final report from the results.
// Same input/output shape as /evaluate — compare results to see the difference.
app.MapPost("/api/kpi/evaluate-with-tools", async (
    KpiEvaluationRequest req,
    KpiEvaluationService kpiService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    try
    {
        var result = await kpiService.EvaluateWithToolsAsync(req, tenantContext.UserId, ct);
        var guardError = ValidateKpiResult(result);
        if (guardError is not null) return guardError;
        return Results.Ok(result);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).RequireAuthorization();

// POST /api/invoice/extract — upload invoice image → AI extracts structured data (vision input)
app.MapPost("/api/invoice/extract", async (
    IFormFile file,
    InvoiceService invoiceService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    if (!file.ContentType.StartsWith("image/"))
        return Results.BadRequest(new { type = "validation_error", message = "Only image files (JPEG, PNG, etc.) are supported." });

    try
    {
        var result = await invoiceService.ExtractAsync(file, tenantContext.UserId, ct);
        return Results.Ok(result);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).DisableAntiforgery().RequireAuthorization();

// POST /api/hr/screen — upload JD text + CV files → AI scores each candidate → ranked JSON result
app.MapPost("/api/hr/screen", async (
    HttpContext ctx,
    HrScreeningService hrService,
    IHttpClientFactory httpFactory,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var form = await ctx.Request.ReadFormAsync(ct);
    var jdText = form["jdText"].FirstOrDefault();
    var files = form.Files;

    if (string.IsNullOrWhiteSpace(jdText))
        return Results.BadRequest(new { type = "validation_error", message = "Job description (jdText field) is required." });
    if (files.Count == 0)
        return Results.BadRequest(new { type = "validation_error", message = "At least one CV file is required." });

    string sanitizedJd;
    try { sanitizedJd = await InputGuard.SanitizeAsync(jdText!, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        return Results.BadRequest(new { type = "validation_error", message = ex.Message });
    }

    try
    {
        var result = await hrService.ScreenAsync(sanitizedJd, files, tenantContext.UserId, ct);
        return Results.Ok(result);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).DisableAntiforgery().RequireAuthorization();

// POST /api/kpi/export-pdf — converts an already-computed KpiEvaluationResult into a downloadable PDF
app.MapPost("/api/kpi/export-pdf", (KpiEvaluationResult result) =>
{
    try
    {
        var bytes = KpiPdfExporter.Export(result);
        var filename = $"kpi-{result.EmployeeName}-{result.Period}.pdf"
            .Replace(' ', '-').Replace('/', '-');
        return Results.File(bytes, "application/pdf", filename);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).RequireAuthorization();

// POST /api/contracts/upload — upload a contract PDF/TXT, extract text+chunks for RAG,
// and run LLM memory extraction to store key facts in memory_entries.
app.MapPost("/api/contracts/upload", async (
    IFormFile file,
    ContractService contractService,
    CancellationToken ct) =>
{
    try
    {
        var result = await contractService.UploadAsync(file, ct);
        return Results.Ok(result);
    }
    catch (NotSupportedException ex)
    {
        return Results.BadRequest(new { type = "validation_error", message = ex.Message });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).DisableAntiforgery().RequireAuthorization();

// GET /api/contracts — list uploaded contracts with memory counts
app.MapGet("/api/contracts", async (
    ContractService contractService,
    CancellationToken ct) =>
{
    var contracts = await contractService.GetAllAsync(ct);
    return Results.Ok(contracts);
}).RequireAuthorization();

// GET /api/contracts/memories — return all stored memory entries for the current tenant
app.MapGet("/api/contracts/memories", async (
    IMemoryService memoryService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var entries = await memoryService.GetAllAsync(tenantContext.UserId, ct);
    return Results.Ok(entries.Select(m => new MemoryEntryResponse(
        m.Id, m.Content, m.SourceDocumentName, m.CreatedAt)));
}).RequireAuthorization();

// POST /api/contracts/{id}/qa/stream — contract-specific Q&A: RAG on this document + memory recall
app.MapPost("/api/contracts/{id:guid}/qa/stream", async (
    Guid id,
    ContractQARequest req,
    ContractQAService qaService,
    IHttpClientFactory httpFactory,
    HttpContext ctx,
    CancellationToken ct) =>
{
    string sanitizedQuestion;
    try { sanitizedQuestion = await InputGuard.SanitizeAsync(req.Question, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    try
    {
        await foreach (var evt in qaService.StreamContractAnswerAsync(id, sanitizedQuestion, ct))
            await WriteEventAsync(ctx, evt, ct);
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// POST /api/contracts/memory/stream — cross-contract query: searches all memory entries (no document required)
app.MapPost("/api/contracts/memory/stream", async (
    ContractMemoryQueryRequest req,
    ContractQAService qaService,
    IHttpClientFactory httpFactory,
    HttpContext ctx,
    CancellationToken ct) =>
{
    string sanitizedQuestion;
    try { sanitizedQuestion = await InputGuard.SanitizeAsync(req.Question, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    try
    {
        await foreach (var evt in qaService.StreamMemoryAnswerAsync(sanitizedQuestion, ct))
            await WriteEventAsync(ctx, evt, ct);
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// POST /api/contracts/{id}/graph-qa/stream — GraphRAG Q&A: graph traversal + RAG + memory (Pattern 11)
app.MapPost("/api/contracts/{id:guid}/graph-qa/stream", async (
    Guid id,
    ContractGraphQARequest req,
    ContractQAService qaService,
    IHttpClientFactory httpFactory,
    HttpContext ctx,
    CancellationToken ct) =>
{
    string sanitizedQuestion;
    try { sanitizedQuestion = await InputGuard.SanitizeAsync(req.Question, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    try
    {
        await foreach (var evt in qaService.StreamGraphAnswerAsync(id, sanitizedQuestion, ct))
            await WriteEventAsync(ctx, evt, ct);
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// GET /api/admin/kpi/metrics — online monitoring: query ai_usage_log for KPI module health
app.MapGet("/api/admin/kpi/metrics", async (AppDbContext db, CancellationToken ct) =>
{
    var logs = await db.AiUsageLogs
        .Where(l => l.Module.StartsWith("kpi-"))
        .OrderByDescending(l => l.CreatedAt)
        .Take(100)
        .ToListAsync(ct);

    var total = logs.Count;
    var avgInputTokens  = total > 0 ? Math.Round(logs.Average(l => l.InputTokens), 1) : 0.0;
    var avgOutputTokens = total > 0 ? Math.Round(logs.Average(l => l.OutputTokens), 1) : 0.0;

    var recentTraces = logs
        .Where(l => l.RawResponse != null)
        .Take(5)
        .Select(l => new
        {
            l.CreatedAt,
            l.Module,
            l.InputTokens,
            l.OutputTokens,
            RawResponsePreview = l.RawResponse!.Length > 200
                ? l.RawResponse[..200] + "…"
                : l.RawResponse,
        })
        .ToList();

    var evalCounts = await db.EvalResults
        .Where(e => e.Module == "kpi")
        .GroupBy(e => e.RunId)
        .Select(g => new { RunId = g.Key, Passed = g.Count(e => e.Passed), Total = g.Count(), RunAt = g.Max(e => e.RunAt) })
        .OrderByDescending(g => g.RunAt)
        .Take(5)
        .ToListAsync(ct);

    return Results.Ok(new
    {
        totalEvaluations = total,
        avgInputTokens,
        avgOutputTokens,
        recentTraces,
        recentEvalRuns = evalCounts,
    });
}).RequireAuthorization();

// POST /api/research/stream — ReAct research agent: Reason + Act + Observe loop (SSE)
// Agent searches documents and contract memory across multiple steps, then emits a final answer.
app.MapPost("/api/research/stream", async (
    ResearchRequest req,
    ResearchAgentService researchService,
    IHttpClientFactory httpFactory,
    ITenantContext tenantContext,
    HttpContext ctx,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Question))
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = "Question is required." }, ct);
        return;
    }

    string sanitizedQuestion;
    try { sanitizedQuestion = await InputGuard.SanitizeAsync(req.Question, httpFactory, ct); }
    catch (InputGuardException ex)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { type = "validation_error", message = ex.Message }, ct);
        return;
    }

    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    try
    {
        await foreach (var evt in researchService.RunAsync(sanitizedQuestion, tenantContext.UserId, ct))
            await WriteEventAsync(ctx, evt, ct);
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// POST /api/support/triage — submit a support ticket; LLM triages and assigns confidence.
// confidence >= 75 → auto_resolved (response sent immediately, no human needed)
// confidence <  75 → pending_review (queued for human to approve or edit)
app.MapPost("/api/support/triage", async (
    TriageRequest req,
    SupportTriageService supportService,
    IHttpClientFactory httpFactory,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.CustomerName))
        return Results.BadRequest(new { type = "validation_error", message = "Customer name is required." });
    if (string.IsNullOrWhiteSpace(req.Message))
        return Results.BadRequest(new { type = "validation_error", message = "Message is required." });

    string sanitizedMessage;
    try { sanitizedMessage = await InputGuard.SanitizeAsync(req.Message.Trim(), httpFactory, ct); }
    catch (InputGuardException ex)
    {
        return Results.BadRequest(new { type = "validation_error", message = ex.Message });
    }

    try
    {
        var ticket = await supportService.TriageAsync(req.CustomerName.Trim(), sanitizedMessage, tenantContext.UserId, ct);
        return Results.Ok(ToTriageResponse(ticket));
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(ex.Message, statusCode: 500);
    }
}).RequireAuthorization();

// GET /api/support/pending — list tickets awaiting human review (status = pending_review)
app.MapGet("/api/support/pending", async (
    SupportTriageService supportService,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var tickets = await supportService.GetPendingAsync(tenantContext.UserId, ct);
    return Results.Ok(tickets.Select(t => new PendingTicketResponse(
        t.Id.ToString(), t.CustomerName, t.Message,
        t.Category, t.Priority, t.Confidence, t.SuggestedResponse, t.CreatedAt)));
}).RequireAuthorization();

// POST /api/support/{id}/resolve — human submits final response (approve as-is or edited)
app.MapPost("/api/support/{id:guid}/resolve", async (
    Guid id,
    ResolveRequest req,
    SupportTriageService supportService,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.FinalResponse))
        return Results.BadRequest(new { type = "validation_error", message = "Final response is required." });

    var ticket = await supportService.ResolveAsync(id, req.FinalResponse.Trim(), ct);
    return ticket is null ? Results.NotFound() : Results.Ok(ToTriageResponse(ticket));
}).RequireAuthorization();

// ── PROCUREMENT: Vendors ─────────────────────────────────────────────────────

// POST /api/vendors
app.MapPost("/api/vendors", async (
    CreateVendorRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Name))
        return Results.BadRequest(new { type = "validation_error", message = "Vendor name is required." });

    var vendor = new Vendor
    {
        TenantId = tenantContext.TenantId,
        UserId = tenantContext.UserId,
        Name = req.Name.Trim(),
        Email = req.Email?.Trim(),
        Phone = req.Phone?.Trim(),
        Category = req.Category.Trim(),
    };
    db.Vendors.Add(vendor);
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToVendorSummary(vendor, 0, 0, 0));
}).RequireAuthorization();

// GET /api/vendors
app.MapGet("/api/vendors", async (
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendors = await db.Vendors
        .Where(v => v.TenantId == tenantContext.TenantId)
        .OrderBy(v => v.Name)
        .Select(v => new
        {
            Vendor = v,
            ContractCount = db.Documents.Count(d => d.VendorId == v.Id),
            InvoiceCount = db.ProcurementInvoices.Count(i => i.VendorId == v.Id),
            PoCount = db.PurchaseOrders.Count(p => p.VendorId == v.Id),
        })
        .ToListAsync(ct);

    return Results.Ok(vendors.Select(x =>
        ToVendorSummary(x.Vendor, x.ContractCount, x.InvoiceCount, x.PoCount)));
}).RequireAuthorization();

// GET /api/vendors/{id}
app.MapGet("/api/vendors/{id:guid}", async (
    Guid id,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendor = await db.Vendors
        .Include(v => v.PurchaseOrders)
        .Include(v => v.Invoices).ThenInclude(i => i.LineItems)
        .Include(v => v.Contracts)
        .FirstOrDefaultAsync(v => v.Id == id && v.TenantId == tenantContext.TenantId, ct);

    if (vendor is null) return Results.NotFound();

    var detail = new VendorDetailResponse(
        vendor.Id, vendor.Name, vendor.Email, vendor.Phone,
        vendor.Category, vendor.Status, vendor.CreatedAt,
        vendor.PurchaseOrders.OrderByDescending(p => p.CreatedAt)
            .Select(p => ToPurchaseOrderResponse(p, vendor.Name)).ToList(),
        vendor.Invoices.OrderByDescending(i => i.CreatedAt)
            .Select(ToInvoiceResponse).ToList(),
        vendor.Contracts.OrderByDescending(c => c.CreatedAt)
            .Select(c => new ContractSummaryResponse(c.Id, c.FileName, c.FileSizeBytes, c.CreatedAt)).ToList());

    return Results.Ok(detail);
}).RequireAuthorization();

// PUT /api/vendors/{id}
app.MapPut("/api/vendors/{id:guid}", async (
    Guid id,
    UpdateVendorRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id && v.TenantId == tenantContext.TenantId, ct);
    if (vendor is null) return Results.NotFound();

    vendor.Name = req.Name.Trim();
    vendor.Email = req.Email?.Trim();
    vendor.Phone = req.Phone?.Trim();
    vendor.Category = req.Category.Trim();
    vendor.Status = req.Status.Trim();
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToVendorSummary(vendor, 0, 0, 0));
}).RequireAuthorization();

// ── PROCUREMENT: Purchase Orders ──────────────────────────────────────────────

// POST /api/vendors/{id}/purchase-orders
app.MapPost("/api/vendors/{id:guid}/purchase-orders", async (
    Guid id,
    CreatePurchaseOrderRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id && v.TenantId == tenantContext.TenantId, ct);
    if (vendor is null) return Results.NotFound();

    if (string.IsNullOrWhiteSpace(req.PoNumber))
        return Results.BadRequest(new { type = "validation_error", message = "PO number is required." });

    var po = new PurchaseOrder
    {
        TenantId = tenantContext.TenantId,
        VendorId = id,
        UserId = tenantContext.UserId,
        PoNumber = req.PoNumber.Trim(),
        Description = req.Description.Trim(),
        TotalAmount = req.TotalAmount,
        Currency = req.Currency.Trim(),
        IssuedAt = req.IssuedAt.HasValue ? DateTime.SpecifyKind(req.IssuedAt.Value, DateTimeKind.Utc) : null,
    };
    db.PurchaseOrders.Add(po);
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToPurchaseOrderResponse(po, vendor.Name));
}).RequireAuthorization();

// GET /api/vendors/{id}/purchase-orders
app.MapGet("/api/vendors/{id:guid}/purchase-orders", async (
    Guid id,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id && v.TenantId == tenantContext.TenantId, ct);
    if (vendor is null) return Results.NotFound();

    var pos = await db.PurchaseOrders
        .Where(p => p.VendorId == id)
        .OrderByDescending(p => p.CreatedAt)
        .ToListAsync(ct);

    return Results.Ok(pos.Select(p => ToPurchaseOrderResponse(p, vendor.Name)));
}).RequireAuthorization();

// ── PROCUREMENT: Invoices ────────────────────────────────────────────────────

// POST /api/procurement/invoices/upload
app.MapPost("/api/procurement/invoices/upload", async (
    IFormFile file,
    InvoiceService invoiceService,
    InvoiceMatchService matchService,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    if (!file.ContentType.StartsWith("image/"))
        return Results.BadRequest(new { type = "validation_error", message = "Only image files are supported." });

    // Extract structured data from the invoice image via AI
    var extracted = await invoiceService.ExtractAsync(file, tenantContext.UserId, ct);

    // Persist to DB
    var invoice = new ProcurementInvoice
    {
        TenantId = tenantContext.TenantId,
        UserId = tenantContext.UserId,
        FileName = file.FileName,
        VendorNameExtracted = extracted.Vendor,
        InvoiceNumber = extracted.InvoiceNumber,
        InvoiceDate = DateTime.TryParse(extracted.InvoiceDate, out var invDate) ? DateTime.SpecifyKind(invDate, DateTimeKind.Utc) : null,
        DueDate = DateTime.TryParse(extracted.DueDate, out var dueDate) ? DateTime.SpecifyKind(dueDate, DateTimeKind.Utc) : null,
        Subtotal = (decimal)extracted.Subtotal,
        TaxAmount = (decimal)extracted.TaxAmount,
        TotalAmount = (decimal)extracted.TotalAmount,
        Currency = extracted.Currency,
        Status = "pending_match",
        LineItems = extracted.LineItems.Select(li => new ProcurementInvoiceLineItem
        {
            Description = li.Description,
            Quantity = (decimal)li.Quantity,
            UnitPrice = (decimal)li.UnitPrice,
            Total = (decimal)li.Total,
        }).ToList(),
    };
    db.ProcurementInvoices.Add(invoice);
    await db.SaveChangesAsync(ct);

    return Results.Ok(ToInvoiceResponse(invoice));
}).DisableAntiforgery().RequireAuthorization();

// GET /api/procurement/invoices
app.MapGet("/api/procurement/invoices", async (
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var invoices = await db.ProcurementInvoices
        .Include(i => i.Vendor)
        .Include(i => i.LineItems)
        .Where(i => i.TenantId == tenantContext.TenantId)
        .OrderByDescending(i => i.CreatedAt)
        .ToListAsync(ct);

    return Results.Ok(invoices.Select(ToInvoiceResponse));
}).RequireAuthorization();

// POST /api/procurement/invoices/{id}/link-vendor — assign vendor + PO, trigger match
app.MapPost("/api/procurement/invoices/{id:guid}/link-vendor", async (
    Guid id,
    LinkInvoiceVendorRequest req,
    InvoiceMatchService matchService,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var invoice = await db.ProcurementInvoices
        .Include(i => i.LineItems)
        .FirstOrDefaultAsync(i => i.Id == id && i.TenantId == tenantContext.TenantId, ct);
    if (invoice is null) return Results.NotFound();

    invoice.VendorId = req.VendorId;
    invoice.PurchaseOrderId = req.PurchaseOrderId;

    PurchaseOrder? po = null;
    if (req.PurchaseOrderId.HasValue)
        po = await db.PurchaseOrders.FindAsync([req.PurchaseOrderId.Value], ct);

    var matchResult = matchService.Match(invoice, po);
    invoice.Status = matchResult.Status;
    invoice.MatchNotes = matchService.FormatMatchNotes(matchResult, po);

    await db.SaveChangesAsync(ct);

    if (invoice.VendorId.HasValue)
        await db.Entry(invoice).Reference(i => i.Vendor).LoadAsync(ct);
    return Results.Ok(ToInvoiceResponse(invoice));
}).RequireAuthorization();

// POST /api/procurement/invoices/{id}/approve
app.MapPost("/api/procurement/invoices/{id:guid}/approve", async (
    Guid id,
    ApproveInvoiceRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var invoice = await db.ProcurementInvoices
        .Include(i => i.Vendor)
        .Include(i => i.LineItems)
        .FirstOrDefaultAsync(i => i.Id == id && i.TenantId == tenantContext.TenantId, ct);
    if (invoice is null) return Results.NotFound();

    invoice.Status = "approved";
    if (!string.IsNullOrWhiteSpace(req.Note))
        invoice.MatchNotes = (invoice.MatchNotes ?? "") + $"\n✓ Approved: {req.Note}";
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToInvoiceResponse(invoice));
}).RequireAuthorization();

// POST /api/procurement/invoices/{id}/dispute
app.MapPost("/api/procurement/invoices/{id:guid}/dispute", async (
    Guid id,
    DisputeInvoiceRequest req,
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var invoice = await db.ProcurementInvoices
        .Include(i => i.Vendor)
        .Include(i => i.LineItems)
        .FirstOrDefaultAsync(i => i.Id == id && i.TenantId == tenantContext.TenantId, ct);
    if (invoice is null) return Results.NotFound();

    invoice.Status = "disputed";
    invoice.MatchNotes = (invoice.MatchNotes ?? "") + $"\n✗ Disputed: {req.Reason}";
    await db.SaveChangesAsync(ct);
    return Results.Ok(ToInvoiceResponse(invoice));
}).RequireAuthorization();

// GET /api/procurement/dashboard
app.MapGet("/api/procurement/dashboard", async (
    AppDbContext db,
    ITenantContext tenantContext,
    CancellationToken ct) =>
{
    var vendors = await db.Vendors.Where(v => v.TenantId == tenantContext.TenantId).ToListAsync(ct);
    var invoices = await db.ProcurementInvoices
        .Include(i => i.Vendor)
        .Where(i => i.TenantId == tenantContext.TenantId)
        .OrderByDescending(i => i.CreatedAt)
        .ToListAsync(ct);

    var startOfMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
    var totalSpend = invoices
        .Where(i => i.Status == "approved" && i.CreatedAt >= startOfMonth)
        .Sum(i => i.TotalAmount);

    var pendingActions = new List<PendingActionItem>();
    foreach (var inv in invoices.Where(i => i.Status == "pending_match").Take(5))
        pendingActions.Add(new PendingActionItem("invoice_pending", $"Invoice from '{inv.VendorNameExtracted}' needs vendor assignment", inv.Id));
    foreach (var inv in invoices.Where(i => i.Status == "mismatch").Take(5))
        pendingActions.Add(new PendingActionItem("invoice_mismatch", $"Invoice #{inv.InvoiceNumber} has a match discrepancy — review required", inv.Id));

    return Results.Ok(new DashboardSummaryResponse(
        TotalVendors: vendors.Count,
        ActiveVendors: vendors.Count(v => v.Status == "active"),
        PendingInvoices: invoices.Count(i => i.Status is "pending_match" or "mismatch"),
        MatchedInvoices: invoices.Count(i => i.Status == "matched"),
        DisputedInvoices: invoices.Count(i => i.Status == "disputed"),
        TotalSpendThisMonth: totalSpend,
        RecentInvoices: invoices.Take(5).Select(i => new RecentInvoiceItem(
            i.Id, i.Vendor?.Name ?? i.VendorNameExtracted,
            i.TotalAmount, i.Currency, i.Status, i.CreatedAt)).ToList(),
        PendingActions: pendingActions));
}).RequireAuthorization();

// POST /api/vendors/{id}/risk/stream — multi-agent vendor risk check (Pattern 6).
// Runs 3 agents in parallel via Task.WhenAll:
//   contract agent  → recalls memory from vendor's linked contracts
//   invoice agent   → computes mismatch rate + disputes from DB (pure C#, no AI)
//   search agent    → cosine-searches all documents for vendor risk signals
// Then synthesises a risk score (CompleteAsync → JSON) and streams the narrative.
app.MapPost("/api/vendors/{id:guid}/risk/stream", async (
    Guid id,
    VendorRiskService riskService,
    AppDbContext db,
    ITenantContext tenantContext,
    HttpContext ctx,
    CancellationToken ct) =>
{
    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    var vendor = await db.Vendors.FirstOrDefaultAsync(v => v.Id == id && v.TenantId == tenantContext.TenantId, ct);
    if (vendor is null)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync("data: {\"message\":\"Vendor not found.\"}\n\n", ct);
        return;
    }

    try
    {
        await foreach (var evt in riskService.RunAsync(id, vendor.Name, tenantContext.UserId, ct))
            await WriteEventAsync(ctx, evt, ct);
    }
    catch (OperationCanceledException) { }
    catch (Exception ex)
    {
        await ctx.Response.WriteAsync("event: error\n", ct);
        await ctx.Response.WriteAsync($"data: {{\"message\":\"{ex.Message}\"}}\n\n", ct);
        await ctx.Response.Body.FlushAsync(ct);
    }
}).RequireAuthorization();

// ── Usage dashboard ──────────────────────────────────────────────────────────
app.MapGet("/api/admin/usage", async (AppDbContext db, ITenantContext tenantContext) =>
{
    const int days = 30;
    var since = DateTime.UtcNow.AddDays(-days);

    var logs = await db.AiUsageLogs
        .Where(l => l.TenantId == tenantContext.TenantId && l.CreatedAt >= since)
        .ToListAsync();

    // Production-equivalent cost using Claude Sonnet 4 pricing.
    // Dev usage is free (Ollama), but this shows what the same volume costs in production.
    const double inputCostPer1M  = 3.0;
    const double outputCostPer1M = 15.0;
    double CalcCost(int input, int output) =>
        input / 1_000_000.0 * inputCostPer1M + output / 1_000_000.0 * outputCostPer1M;

    var byModule = logs
        .GroupBy(l => l.Module)
        .Select(g => new ModuleUsage(
            g.Key,
            g.Count(),
            g.Sum(l => l.InputTokens),
            g.Sum(l => l.OutputTokens),
            Math.Round(CalcCost(g.Sum(l => l.InputTokens), g.Sum(l => l.OutputTokens)), 4)))
        .OrderByDescending(m => m.InputTokens + m.OutputTokens)
        .ToList();

    var byDay = logs
        .GroupBy(l => l.CreatedAt.Date)
        .Select(g => new DailyUsage(
            g.Key.ToString("yyyy-MM-dd"),
            g.Count(),
            g.Sum(l => l.InputTokens),
            g.Sum(l => l.OutputTokens)))
        .OrderBy(d => d.Date)
        .ToList();

    var totalInput  = logs.Sum(l => l.InputTokens);
    var totalOutput = logs.Sum(l => l.OutputTokens);

    return Results.Ok(new UsageSummaryResponse(
        days,
        logs.Count,
        totalInput,
        totalOutput,
        Math.Round(CalcCost(totalInput, totalOutput), 4),
        byModule,
        byDay));
}).RequireAuthorization();

app.Run();

static TriageResponse ToTriageResponse(SupportTicket t) => new(
    t.Id.ToString(), t.Status, t.Category, t.Priority,
    t.Confidence, t.SuggestedResponse, t.FinalResponse, t.CreatedAt);

static VendorSummaryResponse ToVendorSummary(Vendor v, int contracts, int invoices, int pos) => new(
    v.Id, v.Name, v.Email, v.Phone, v.Category, v.Status, v.CreatedAt,
    contracts, invoices, pos);

static PurchaseOrderResponse ToPurchaseOrderResponse(PurchaseOrder p, string vendorName) => new(
    p.Id, p.VendorId, vendorName, p.PoNumber, p.Description,
    p.TotalAmount, p.Currency, p.Status, p.IssuedAt, p.CreatedAt);

static ProcurementInvoiceResponse ToInvoiceResponse(ProcurementInvoice i) => new(
    i.Id, i.VendorId, i.Vendor?.Name, i.PurchaseOrderId,
    i.FileName, i.VendorNameExtracted, i.InvoiceNumber,
    i.InvoiceDate, i.DueDate,
    i.Subtotal, i.TaxAmount, i.TotalAmount, i.Currency,
    i.Status, i.MatchNotes, i.CreatedAt,
    i.LineItems.Select(li => new LineItemResponse(li.Description, li.Quantity, li.UnitPrice, li.Total)).ToList());

// Output guardrails — sanity-checks KpiEvaluationResult before returning to frontend.
// /evaluate computes numbers in C# so violations here indicate a bug in our own logic, not the LLM.
// /evaluate-with-tools still uses LLM for scoring so guardrails matter more there.
static IResult? ValidateKpiResult(KpiEvaluationResult result)
{
    string[] validRatings = ["Excellent", "Good", "Needs Improvement", "Unsatisfactory"];

    if (!validRatings.Contains(result.Rating))
        return Results.UnprocessableEntity(new
        {
            type = "guardrail_violation",
            message = $"Invalid rating '{result.Rating}'. Expected one of: {string.Join(", ", validRatings)}"
        });

    if (result.OverallScore < 0 || result.OverallScore > 100)
        return Results.UnprocessableEntity(new
        {
            type = "guardrail_violation",
            message = $"overallScore out of range: {result.OverallScore}. Expected [0, 100]."
        });

    foreach (var kpi in result.KpiResults ?? [])
    {
        if (kpi.AchievementPercent < 0)
            return Results.UnprocessableEntity(new
            {
                type = "guardrail_violation",
                message = $"KPI '{kpi.Name}' has negative achievementPercent: {kpi.AchievementPercent}"
            });
    }

    return null;
}

// Shared SSE writer
static async Task WriteEventAsync(HttpContext ctx, object evt, CancellationToken ct)
{
    var (eventName, data) = evt switch
    {
        TokenEvent t          => ("token", (object)t),
        DoneEvent d           => ("done", (object)d),
        ErrorEvent e          => ("error", (object)e),
        ResearchStepEvent r    => ("step",        (object)r),
        VendorRiskStepEvent vs => ("risk_step",   (object)vs),
        VendorRiskResultEvent vr => ("risk_result", (object)vr),
        _                      => ("unknown",     evt)
    };
    await ctx.Response.WriteAsync($"event: {eventName}\n", ct);
    await ctx.Response.WriteAsync($"data: {JsonSerializer.Serialize(data, AppJson.Options)}\n\n", ct);
    await ctx.Response.Body.FlushAsync(ct);
}

static string ParsePostgresUri(string value)
{
    if (!value.StartsWith("postgresql://") && !value.StartsWith("postgres://"))
        return value;

    var uri = new Uri(value);
    var userInfo = uri.UserInfo.Split(':', 2);
    var username = Uri.UnescapeDataString(userInfo[0]);
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
    var database = uri.AbsolutePath.TrimStart('/');
    var port = uri.Port > 0 ? uri.Port : 5432;

    return $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password}";
}

static string? FindEnvFile(string fileName)
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null)
    {
        var candidate = Path.Combine(dir.FullName, fileName);
        if (File.Exists(candidate)) return candidate;
        dir = dir.Parent;
    }
    return null;
}

static void LoadDotEnv(string path)
{
    foreach (var line in File.ReadAllLines(path))
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith('#') || !trimmed.Contains('=')) continue;
        var idx = trimmed.IndexOf('=');
        var key = trimmed[..idx].Trim();
        var val = trimmed[(idx + 1)..].Trim().Trim('"');
        if (!string.IsNullOrEmpty(key))
            Environment.SetEnvironmentVariable(key, val);
    }
}

internal static class AppJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
