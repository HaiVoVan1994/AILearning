# Progress — QuyTrinhAI Implementation History

> Full backend/frontend task checklists per phase and module.
> For architecture, patterns, and decisions, see [CLAUDE.md](../CLAUDE.md).

---

## Phase 1 — Foundation + Document Q&A ✅ COMPLETE

**Learning goals:** prompt engineering, streaming, RAG, embeddings, context management.

### Backend

- [x] .NET 10 Minimal API scaffold with health check (`GET /health`)
- [x] Local Postgres connection via EF Core 10 + Npgsql
- [x] `ai_usage_log` table — input/output tokens, model, module, timestamp
- [x] `documents` table — file metadata per user
- [x] `document_chunks` table — chunked text + `real[]` embedding
- [x] `POST /api/chat/stream` — streams Ollama response via SSE
- [x] Ollama `llama3.1` integration with NDJSON streaming
- [x] System prompt injection per module (`DocumentQAPrompt.cs`)
- [x] Token usage logged after each completion
- [x] `POST /api/documents/upload` — extract text (PDF/TXT), chunk (1500 chars, 150 overlap), embed
- [x] `GET /api/documents` — list documents for user
- [x] `POST /api/documents/qa/stream` — RAG: retrieve → inject context → stream answer
- [x] `conversations` and `messages` tables — DB-backed conversation persistence
- [x] `POST /api/chat/conversations` — create conversation (title = first message, truncated to 100 chars)
- [x] `GET /api/chat/conversations` — list conversations newest-first
- [x] `GET /api/chat/conversations/{id}/messages` — load conversation history
- [x] Multi-turn chat — `POST /api/chat/stream` loads history, persists messages, routes to `StreamChatWithHistoryAsync`
- [ ] Simple JWT auth (email + password)
- [ ] Docker Compose for local dev
- [ ] FluentValidation for request validation
- [ ] Serilog structured logging

### Frontend

- [x] Vite + React 19 + TypeScript 6 + Tailwind v4 scaffold
- [x] Landing page — full Notion-style design (`/`)
- [x] `ChatPage` — streaming chat UI with conversation sidebar + history reload (`/app/chat`)
- [x] `DocumentQAPage` — upload + select + chat with document (`/app/documents`)
- [x] `useStream` hook — generic `StreamerFn` pattern, cancel support
- [x] Loading, error, and empty states on all AI components
- [x] `AppLayout` — shared left sidebar with `NavLink` active states; all `/app/*` routes nested inside it
- [ ] Login page (JWT auth)

---

## Phase 2 — Business workflow modules ✅ COMPLETE

**Learning goals:** tool use, structured output, PDF generation, agentic patterns.

### Module A — KPI employee evaluation ✅ PDF EXPORT COMPLETE

- [x] `KpiEvaluationRequest` / `KpiEvaluationResult` / `KpiResult` DTOs (`KpiDtos.cs`)
- [x] `ILlmService.CompleteAsync` — non-streaming, buffers all tokens → returns `string`
- [x] `OllamaService.CompleteAsync` — reuses `StreamOllamaMessagesAsync`, collects into `StringBuilder`
- [x] `JsonExtractor` — strips markdown fences, regex fallback, handles `{}` and `[]` shapes
- [x] `KpiEvaluationPrompt` — `ProseSystem` (schema only) + `BuildProseUserMessage` (rating directive at top of user message)
- [x] `KpiEvaluationService.EvaluateAsync` — 3-step: C# numeric fields + LLM prose + C# merge
- [x] `POST /api/kpi/evaluate` — plain HTTP JSON (not SSE)
- [x] `ValidateKpiResult` guardrail — 422 on invalid rating, overallScore out of [0,100], negative achievementPercent
- [x] `KpiEvaluationPage` — JSON textarea → spinner → scored table with color-coded statuses (`/app/kpi`)
- [x] `ToolDefinition` / `ToolPropertySchema` / `ToolParametersSchema` / `ToolFunctionSchema` DTOs
- [x] `ILlmService.CompleteWithToolsAsync` — agentic loop: non-streaming, execute tools, repeat until no tool_calls
- [x] `OllamaService.CompleteWithToolsAsync` — `CallOllamaNonStreamingAsync` uses `stream: false`
- [x] `KpiCalculator` — tool schema + deterministic C# math
- [x] `KpiToolUsePrompt` — instructs model to call `calculate_kpi_score` for every KPI, then emit final JSON
- [x] `KpiEvaluationService.EvaluateWithToolsAsync` — wires tool definition + executor into LLM loop
- [x] `POST /api/kpi/evaluate-with-tools` — same input/output as `/evaluate`
- [x] `KpiPdfExporter` — QuestPDF 2026.5: header, score card, KPI table (color-coded), recommendations, footer
- [x] `POST /api/kpi/export-pdf` — accepts `KpiEvaluationResult` JSON, returns `application/pdf`
- [x] `exportKpiPdf()` in `api.ts` — posts result, triggers browser download via temporary `<a>`
- [x] Export PDF button in `KpiEvaluationPage` — loading state + inline error
- [x] `evals/kpi.eval.json` — 9 golden test cases
- [x] `eval_results` table — module, run_id, case_id, passed, det_score, judge_score, failure_reason, model, run_at
- [x] `EvalResult` model + `EvalResults` DbSet in `AppDbContext`
- [x] `QuyTrinhAI.Evals` console project — loads goldens, calls `/api/kpi/evaluate`, deterministic checks, LLM judge, saves results
- [ ] CSV file upload (instead of JSON textarea)

### Module B — Invoice extraction + PDF billing ✅ EXTRACTION COMPLETE

- [x] `InvoiceLineItem` / `InvoiceExtractionResult` DTOs (`InvoiceDtos.cs`)
- [x] `ILlmService.CompleteWithImageAsync` — vision call: base64 image → `string` (qwen2.5vl:7b, `stream: false`)
- [x] `OllamaService.CompleteWithImageAsync` — sends `images: ["base64"]` in user message
- [x] `InvoiceExtractionPrompt` — two prompt sets: `TranscribeSystem/User` (OCR) + `StructureSystem/BuildStructureUser` (JSON)
- [x] `InvoiceService.ExtractAsync` — step 1: vision OCR; step 2: llama3.1 JSON structure; retry up to 3×
- [x] `POST /api/invoice/extract` — multipart `IFormFile`, validates `image/*`, returns `InvoiceExtractionResult`
- [x] `InvoicePage` — drag-and-drop, image preview, two-step loading, vendor/date card, line items table (`/app/invoice`)
- [ ] PDF billing report generation (QuestPDF — same pattern as KPI export)
- [ ] Support PDF file input (currently image only)

### Module C — HR candidate screening ✅ COMPLETE

- [x] `CandidateScore` / `HrScreeningResult` DTOs (`HrScreeningDtos.cs`)
- [x] `HrScreeningPrompt` — JD in system prompt, CV in user message; JSON schema with score, reasoning, skills
- [x] `HrScreeningService.ScreenAsync` — loops CVs: extract text → `CompleteAsync` → `JsonExtractor` → retry up to 2×; C# sorts by score desc
- [x] Text extraction reused: PdfPig for PDF, StreamReader for TXT; fallback score on extraction failure
- [x] `POST /api/hr/screen` — multipart: `jdText` field + `files` collection; `.DisableAntiforgery()`
- [x] `HrScreeningPage` — JD textarea + multi-file CV upload (drag-and-drop, remove buttons, max 10); ranked cards (`/app/hr`)
- [ ] CSV batch candidate input
- [ ] PDF screening report
- [ ] Word (.docx) CV support

---

## Phase 3 — Long-term memory + production readiness ✅ PARTIAL

### Module D — Contract review + long-term memory ✅ COMPLETE

- [x] `memory_entries` table — `user_id`, `content`, `embedding` (`real[]`), `source_document_id`, `source_document_name`, `created_at`
- [x] `MemoryEntry` model; `MemoryRecallResult` record — wraps entry + `float Similarity`
- [x] `IMemoryService` — `RememberAsync`, `RecallAsync(topK, minSimilarity)`, `GetAllAsync`
- [x] `MemoryService` — cosine + BM25 hybrid recall; blend = 0.6 × cosine + 0.4 × BM25_normalized; `BM25Scorer.cs` pure C#
- [x] `ContractMemoryPrompt` — extracts up to 20 key facts as JSON array (parties, payment terms, SLAs, remedies, penalties, liability caps, governing law)
- [x] `ContractService.UploadAsync` — text extraction → RAG chunk+embed → LLM memory extraction → `RememberAsync` per fact
- [x] `ContractQAPrompt` — three builders: `BuildMemoryOnlySystem`, `BuildMemoryAndContextSystem`, `BuildContextOnlySystem`
- [x] `ContractQAService.StreamContractAnswerAsync` — smart routing: top recall score ≥ 0.50 AND different doc → memory-only (no RAG)
- [x] `ContractQAService.StreamMemoryAnswerAsync` — cross-contract mode: memory only
- [x] `POST /api/contracts/upload`, `GET /api/contracts`, `GET /api/contracts/memories`
- [x] `POST /api/contracts/{id}/qa/stream`, `POST /api/contracts/memory/stream`
- [x] `JsonExtractor` extended to handle `[...]` arrays
- [x] `ContractPage` — upload, list with memory counts, two chat modes (`/app/contracts`)
- [ ] Memory versioning — detect stale facts on revised contract upload (needs `tenant_id` first)
- [ ] Memory evals — golden Q&A pairs per contract

### Phase 3 infrastructure — PENDING

- [ ] `tenant_id` on all tables + Row-Level Security on Postgres
- [ ] Migrate DB from local Postgres to Neon serverless
- [ ] Evaluate pgvector once `Pgvector.EntityFrameworkCore` supports EF Core 10.0.8+
- [ ] Azure AD B2C for authentication
- [ ] Azure Container Apps deployment
- [ ] Azure Key Vault for secrets
- [ ] GitHub Actions CI/CD pipeline
- [ ] Rate limiting per tenant
- [ ] Usage dashboard per tenant

---

## Phase 4 — Advanced AI ✅ COMPLETE

### Module E — Research agent (ReAct pattern) ✅ COMPLETE

- [x] `ResearchRequest` / `ResearchStepEvent` DTOs (`ResearchDtos.cs`) — `string StepType` (not enum)
- [x] `ResearchAgentPrompt` — ReAct system prompt + `BuildUser(question, scratchpad)`
- [x] `ResearchAgentService` — ReAct loop: `MaxIterations=8`, regex parsing, 3 tools, yields `ResearchStepEvent`
- [x] Tool: `search_documents` — cosine search across all user document chunks (direct EF Core, not single-doc service)
- [x] Tool: `recall_memory` — delegates to `IMemoryService.RecallAsync(topK:5, minSimilarity:0.2f)`
- [x] Tool: `calculate` — `DataTable.Compute()`, no external packages
- [x] `POST /api/research/stream` — streams `ResearchStepEvent` SSE events per step
- [x] `postResearchStream` + `ResearchStep` interface in `api.ts` — custom SSE reader for `step`/`done`/`error`
- [x] `ResearchPage` — question textarea, live reasoning trace, collapsible observations, final answer card (`/app/research`)

### Module F — Support triage with human-in-the-loop ✅ COMPLETE

- [x] `SupportTicket` model — `category`, `priority`, `confidence`, `suggestedResponse`, `status`, `finalResponse`, `resolvedAt`
- [x] `TriageRequest` / `TriageResponse` / `PendingTicketResponse` / `ResolveRequest` DTOs
- [x] `SupportTriagePrompt` — JSON schema with `confidence: 0-100`; explicit `MUST use when` for 0-49 tier
- [x] `SupportTriageService.TriageAsync` — `CompleteAsync` → `JsonExtractor` → `TriageAnalysis`; 3-attempt retry; `ApplyConfidenceCap`
- [x] `ApplyConfidenceCap` — scans raw message for ~14 high-risk keyword patterns; caps at 40 if match or category=="escalation"
- [x] `AutoResolveThreshold = 75` — C# constant, not a prompt instruction
- [x] `support_tickets` table — snake_case columns, two indexes (`user_id`, `status`)
- [x] `POST /api/support/triage`, `GET /api/support/pending`, `POST /api/support/{id:guid}/resolve`
- [x] EF Core migration `AddSupportTickets` — applied
- [x] `SupportPage` — two-panel layout: submit form + review queue (`/app/support`)
- [x] `TriageResultCard` — confidence bar (green ≥75, amber 50-74, red <50), priority badge, category badge
- [x] `PendingTicketCard` — editable textarea pre-filled with `suggestedResponse`, Send Response button
- [x] `triageTicket` / `listPendingTickets` / `resolveTicket` in `api.ts`
