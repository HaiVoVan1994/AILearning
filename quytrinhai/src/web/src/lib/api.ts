import { useAuthStore } from './authStore'

const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? ''

function authHeaders(): Record<string, string> {
  const token = useAuthStore.getState().token
  return token ? { Authorization: `Bearer ${token}` } : {}
}

export interface ConversationResponse {
  id: string
  title: string
  createdAt: string
  updatedAt: string
}

export interface MessageResponse {
  id: string
  role: 'user' | 'assistant'
  content: string
  inputTokens: number
  outputTokens: number
  createdAt: string
}

export interface DocumentResponse {
  id: string
  fileName: string
  contentType: string
  fileSizeBytes: number
  createdAt: string
  chunkCount: number
}

// Shared SSE stream reader used by both chat and document QA endpoints
async function readSseStream(
  res: Response,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
) {
  if (!res.body) { onError('No response body'); return }

  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''

  while (true) {
    const { done, value } = await reader.read()
    if (done) break

    buffer += decoder.decode(value, { stream: true })
    const parts = buffer.split('\n\n')
    buffer = parts.pop() ?? ''

    for (const part of parts) {
      const lines = part.trim().split('\n')
      const eventLine = lines.find((l) => l.startsWith('event:'))
      const dataLine = lines.find((l) => l.startsWith('data:'))
      if (!eventLine || !dataLine) continue

      const event = eventLine.slice(7).trim()
      const data = JSON.parse(dataLine.slice(5).trim()) as Record<string, unknown>

      if (event === 'token') onToken(data.text as string)
      else if (event === 'done') onDone(data.usage as { inputTokens: number; outputTokens: number; model: string })
      else if (event === 'error') onError(data.message as string)
    }
  }
}

export async function postChatStream(
  message: string,
  conversationId: string | null,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/chat/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ message, conversationId }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  await readSseStream(res, onToken, onDone, onError)
}

export async function createConversation(firstMessage: string): Promise<ConversationResponse> {
  const res = await fetch(`${BASE_URL}/api/chat/conversations`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ firstMessage }),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ConversationResponse>
}

export async function listConversations(): Promise<ConversationResponse[]> {
  const res = await fetch(`${BASE_URL}/api/chat/conversations`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ConversationResponse[]>
}

export async function getConversationMessages(conversationId: string): Promise<MessageResponse[]> {
  const res = await fetch(`${BASE_URL}/api/chat/conversations/${conversationId}/messages`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<MessageResponse[]>
}

export async function uploadDocument(file: File): Promise<DocumentResponse> {
  const formData = new FormData()
  formData.append('file', file)
  const res = await fetch(`${BASE_URL}/api/documents/upload`, {
    method: 'POST',
    headers: authHeaders(),
    body: formData,
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string }
    throw new Error(body.message ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<DocumentResponse>
}

export async function listDocuments(): Promise<DocumentResponse[]> {
  const res = await fetch(`${BASE_URL}/api/documents`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<DocumentResponse[]>
}

// --- KPI Evaluation ---

export interface KpiInput {
  name: string
  target: number
  actual: number
  unit: string
}

export interface KpiEvaluationRequest {
  employeeName: string
  period: string
  kpis: KpiInput[]
}

export interface KpiResult {
  name: string
  target: number
  actual: number
  achievementPercent: number
  status: 'Exceeded Target' | 'Met Target' | 'Below Target'
  comment: string
}

export interface KpiEvaluationResult {
  employeeName: string
  period: string
  overallScore: number
  rating: 'Excellent' | 'Good' | 'Needs Improvement' | 'Unsatisfactory'
  summary: string
  kpiResults: KpiResult[]
  recommendations: string[]
}

export async function exportKpiPdf(result: KpiEvaluationResult): Promise<void> {
  const res = await fetch(`${BASE_URL}/api/kpi/export-pdf`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(result),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  const blob = await res.blob()
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = `kpi-${result.employeeName}-${result.period}.pdf`.replace(/\s+/g, '-')
  a.click()
  URL.revokeObjectURL(url)
}

// --- Invoice Extraction ---

export interface InvoiceLineItem {
  description: string
  quantity: number
  unitPrice: number
  total: number
}

export interface InvoiceExtractionResult {
  vendor: string
  invoiceNumber: string
  invoiceDate: string
  dueDate: string
  lineItems: InvoiceLineItem[]
  subtotal: number
  taxAmount: number
  totalAmount: number
  currency: string
}

export async function extractInvoice(file: File): Promise<InvoiceExtractionResult> {
  const formData = new FormData()
  formData.append('file', file)
  const res = await fetch(`${BASE_URL}/api/invoice/extract`, {
    method: 'POST',
    headers: authHeaders(),
    body: formData,
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string; detail?: string }
    throw new Error(body.message ?? body.detail ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<InvoiceExtractionResult>
}

export async function evaluateKpi(request: KpiEvaluationRequest): Promise<KpiEvaluationResult> {
  const res = await fetch(`${BASE_URL}/api/kpi/evaluate-with-tools`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(request),
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ detail: `HTTP ${res.status}` })) as { detail?: string }
    throw new Error(body.detail ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<KpiEvaluationResult>
}

// --- HR Screening ---

export interface CandidateScore {
  candidateName: string
  overallScore: number
  matchLevel: 'Strong Match' | 'Good Match' | 'Weak Match'
  matchedSkills: string[]
  missingSkills: string[]
  yearsOfExperience: number
  experienceSummary: string
  reasoning: string
  recommendation: string
}

export interface HrScreeningResult {
  jobTitle: string
  totalCandidates: number
  rankedCandidates: CandidateScore[]
}

export async function screenCandidates(
  jdText: string,
  cvFiles: File[],
): Promise<HrScreeningResult> {
  const formData = new FormData()
  formData.append('jdText', jdText)
  for (const file of cvFiles) {
    formData.append('files', file)
  }
  const res = await fetch(`${BASE_URL}/api/hr/screen`, {
    method: 'POST',
    headers: authHeaders(),
    body: formData,
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string; detail?: string }
    throw new Error(body.message ?? body.detail ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<HrScreeningResult>
}

// --- Contract Review + Long-term Memory ---

export interface ContractUploadResponse {
  documentId: string
  fileName: string
  memoriesExtracted: number
  entitiesExtracted: number
  createdAt: string
}

export interface ContractListResponse {
  documentId: string
  fileName: string
  fileSizeBytes: number
  memoryCount: number
  createdAt: string
}

export interface MemoryEntryResponse {
  id: string
  content: string
  sourceDocumentName: string | null
  createdAt: string
}

export async function uploadContract(file: File): Promise<ContractUploadResponse> {
  const formData = new FormData()
  formData.append('file', file)
  const res = await fetch(`${BASE_URL}/api/contracts/upload`, {
    method: 'POST',
    headers: authHeaders(),
    body: formData,
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string }
    throw new Error(body.message ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<ContractUploadResponse>
}

export async function listContracts(): Promise<ContractListResponse[]> {
  const res = await fetch(`${BASE_URL}/api/contracts`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ContractListResponse[]>
}

export async function listMemories(): Promise<MemoryEntryResponse[]> {
  const res = await fetch(`${BASE_URL}/api/contracts/memories`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<MemoryEntryResponse[]>
}

export async function postContractQAStream(
  documentId: string,
  question: string,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/contracts/${documentId}/qa/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ documentId, question }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  await readSseStream(res, onToken, onDone, onError)
}

export async function postContractGraphQAStream(
  documentId: string,
  question: string,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/contracts/${documentId}/graph-qa/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ documentId, question }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  await readSseStream(res, onToken, onDone, onError)
}

export async function postContractMemoryStream(
  question: string,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/contracts/memory/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ question }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  await readSseStream(res, onToken, onDone, onError)
}

// --- Research Agent ---

export interface ResearchStep {
  stepType: 'thought' | 'action' | 'observation' | 'finalAnswer'
  text: string
  tool?: string
  input?: string
}

export async function postResearchStream(
  question: string,
  onStep: (step: ResearchStep) => void,
  onDone: () => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/research/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ question }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  if (!res.body) { onError('No response body'); return }

  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''

  while (true) {
    const { done, value } = await reader.read()
    if (done) break

    buffer += decoder.decode(value, { stream: true })
    const parts = buffer.split('\n\n')
    buffer = parts.pop() ?? ''

    for (const part of parts) {
      const lines = part.trim().split('\n')
      const eventLine = lines.find((l) => l.startsWith('event:'))
      const dataLine = lines.find((l) => l.startsWith('data:'))
      if (!eventLine || !dataLine) continue

      const event = eventLine.slice(7).trim()
      const data = JSON.parse(dataLine.slice(5).trim()) as Record<string, unknown>

      if (event === 'step') onStep(data as unknown as ResearchStep)
      else if (event === 'done') onDone()
      else if (event === 'error') onError(data.message as string)
    }
  }
}

// --- Support Triage (Module F — human-in-the-loop) ---

export interface TriageResponse {
  ticketId: string
  status: 'auto_resolved' | 'pending_review' | 'resolved'
  category: string
  priority: 'low' | 'medium' | 'high' | 'critical'
  confidence: number
  suggestedResponse: string
  finalResponse: string | null
  createdAt: string
}

export interface PendingTicketResponse {
  ticketId: string
  customerName: string
  message: string
  category: string
  priority: 'low' | 'medium' | 'high' | 'critical'
  confidence: number
  suggestedResponse: string
  createdAt: string
}

export async function triageTicket(customerName: string, message: string): Promise<TriageResponse> {
  const res = await fetch(`${BASE_URL}/api/support/triage`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ customerName, message }),
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string; detail?: string }
    throw new Error(body.message ?? body.detail ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<TriageResponse>
}

export async function listPendingTickets(): Promise<PendingTicketResponse[]> {
  const res = await fetch(`${BASE_URL}/api/support/pending`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<PendingTicketResponse[]>
}

export async function resolveTicket(ticketId: string, finalResponse: string): Promise<TriageResponse> {
  const res = await fetch(`${BASE_URL}/api/support/${ticketId}/resolve`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ finalResponse }),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<TriageResponse>
}

// ── Procurement ──────────────────────────────────────────────────────────────

export interface VendorSummary {
  id: string
  name: string
  email: string | null
  phone: string | null
  category: string
  status: string
  createdAt: string
  contractCount: number
  invoiceCount: number
  purchaseOrderCount: number
}

export interface ContractSummary {
  id: string
  fileName: string
  fileSizeBytes: number
  createdAt: string
}

export interface PurchaseOrderResponse {
  id: string
  vendorId: string
  vendorName: string
  poNumber: string
  description: string
  totalAmount: number
  currency: string
  status: string
  issuedAt: string | null
  createdAt: string
}

export interface ProcurementInvoiceLineItem {
  description: string
  quantity: number
  unitPrice: number
  total: number
}

export interface ProcurementInvoice {
  id: string
  vendorId: string | null
  vendorName: string | null
  purchaseOrderId: string | null
  fileName: string
  vendorNameExtracted: string
  invoiceNumber: string
  invoiceDate: string | null
  dueDate: string | null
  subtotal: number
  taxAmount: number
  totalAmount: number
  currency: string
  status: string
  matchNotes: string | null
  createdAt: string
  lineItems: ProcurementInvoiceLineItem[]
}

export interface VendorDetail extends VendorSummary {
  purchaseOrders: PurchaseOrderResponse[]
  invoices: ProcurementInvoice[]
  contracts: ContractSummary[]
}

export interface DashboardSummary {
  totalVendors: number
  activeVendors: number
  pendingInvoices: number
  matchedInvoices: number
  disputedInvoices: number
  totalSpendThisMonth: number
  recentInvoices: Array<{ id: string; vendorName: string; totalAmount: number; currency: string; status: string; createdAt: string }>
  pendingActions: Array<{ type: string; description: string; entityId: string }>
}

export async function getDashboard(): Promise<DashboardSummary> {
  const res = await fetch(`${BASE_URL}/api/procurement/dashboard`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<DashboardSummary>
}

export async function listVendors(): Promise<VendorSummary[]> {
  const res = await fetch(`${BASE_URL}/api/vendors`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<VendorSummary[]>
}

export async function getVendor(id: string): Promise<VendorDetail> {
  const res = await fetch(`${BASE_URL}/api/vendors/${id}`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<VendorDetail>
}

export async function createVendor(data: { name: string; email?: string; phone?: string; category: string }): Promise<VendorSummary> {
  const res = await fetch(`${BASE_URL}/api/vendors`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(data),
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string }
    throw new Error(body.message ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<VendorSummary>
}

export async function updateVendor(id: string, data: { name: string; email?: string; phone?: string; category: string; status: string }): Promise<VendorSummary> {
  const res = await fetch(`${BASE_URL}/api/vendors/${id}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(data),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<VendorSummary>
}

export async function createPurchaseOrder(
  vendorId: string,
  data: { poNumber: string; description: string; totalAmount: number; currency: string; issuedAt?: string },
): Promise<PurchaseOrderResponse> {
  const res = await fetch(`${BASE_URL}/api/vendors/${vendorId}/purchase-orders`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(data),
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string }
    throw new Error(body.message ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<PurchaseOrderResponse>
}

export async function uploadProcurementInvoice(file: File): Promise<ProcurementInvoice> {
  const formData = new FormData()
  formData.append('file', file)
  const res = await fetch(`${BASE_URL}/api/procurement/invoices/upload`, {
    method: 'POST',
    headers: authHeaders(),
    body: formData,
  })
  if (!res.ok) {
    const body = await res.json().catch(() => ({ message: `HTTP ${res.status}` })) as { message?: string }
    throw new Error(body.message ?? `HTTP ${res.status}`)
  }
  return res.json() as Promise<ProcurementInvoice>
}

export async function listProcurementInvoices(): Promise<ProcurementInvoice[]> {
  const res = await fetch(`${BASE_URL}/api/procurement/invoices`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ProcurementInvoice[]>
}

export async function linkInvoiceVendor(invoiceId: string, vendorId: string, purchaseOrderId?: string): Promise<ProcurementInvoice> {
  const res = await fetch(`${BASE_URL}/api/procurement/invoices/${invoiceId}/link-vendor`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ vendorId, purchaseOrderId: purchaseOrderId ?? null }),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ProcurementInvoice>
}

export async function approveInvoice(invoiceId: string, note?: string): Promise<ProcurementInvoice> {
  const res = await fetch(`${BASE_URL}/api/procurement/invoices/${invoiceId}/approve`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ note: note ?? null }),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ProcurementInvoice>
}

export async function disputeInvoice(invoiceId: string, reason: string): Promise<ProcurementInvoice> {
  const res = await fetch(`${BASE_URL}/api/procurement/invoices/${invoiceId}/dispute`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ reason }),
  })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json() as Promise<ProcurementInvoice>
}

// ── Vendor Risk (Pattern 6 — Multi-agent) ────────────────────────────────────

export interface VendorRiskStep {
  stepType: 'start' | 'agent_done' | 'synthesis'
  agentName: 'all' | 'contract' | 'invoice' | 'search' | 'orchestrator'
  text: string
}

export interface VendorRiskResult {
  riskScore: number
  riskLevel: 'low' | 'medium' | 'high' | 'critical'
  riskFactors: string[]
}

export async function postVendorRiskStream(
  vendorId: string,
  onStep: (step: VendorRiskStep) => void,
  onResult: (result: VendorRiskResult) => void,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
): Promise<void> {
  const res = await fetch(`${BASE_URL}/api/vendors/${vendorId}/risk/stream`, {
    method: 'POST',
    headers: { ...authHeaders() },
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  if (!res.body) { onError('No response body'); return }

  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''

  while (true) {
    const { done, value } = await reader.read()
    if (done) break

    buffer += decoder.decode(value, { stream: true })
    const parts = buffer.split('\n\n')
    buffer = parts.pop() ?? ''

    for (const part of parts) {
      const lines = part.trim().split('\n')
      const eventLine = lines.find((l) => l.startsWith('event:'))
      const dataLine = lines.find((l) => l.startsWith('data:'))
      if (!eventLine || !dataLine) continue

      const event = eventLine.slice(7).trim()
      const data = JSON.parse(dataLine.slice(5).trim()) as Record<string, unknown>

      if (event === 'risk_step') onStep(data as unknown as VendorRiskStep)
      else if (event === 'risk_result') onResult(data as unknown as VendorRiskResult)
      else if (event === 'token') onToken(data.text as string)
      else if (event === 'done') onDone(data.usage as { inputTokens: number; outputTokens: number; model: string })
      else if (event === 'error') onError(data.message as string)
    }
  }
}

export async function postDocumentQAStream(
  documentId: string,
  question: string,
  onToken: (text: string) => void,
  onDone: (usage: { inputTokens: number; outputTokens: number; model: string }) => void,
  onError: (msg: string) => void,
  signal?: AbortSignal,
) {
  const res = await fetch(`${BASE_URL}/api/documents/qa/stream`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify({ documentId, question }),
    signal,
  })
  if (!res.ok) { onError(`HTTP ${res.status}`); return }
  await readSseStream(res, onToken, onDone, onError)
}

// ── Usage dashboard ──────────────────────────────────────────────────────────
export interface ModuleUsage {
  module: string
  calls: number
  inputTokens: number
  outputTokens: number
  estimatedCostUsd: number
}

export interface DailyUsage {
  date: string
  calls: number
  inputTokens: number
  outputTokens: number
}

export interface UsageSummary {
  periodDays: number
  totalCalls: number
  totalInputTokens: number
  totalOutputTokens: number
  estimatedProdCostUsd: number
  byModule: ModuleUsage[]
  byDay: DailyUsage[]
}

export async function getUsage(): Promise<UsageSummary> {
  const res = await fetch(`${BASE_URL}/api/admin/usage`, { headers: authHeaders() })
  if (!res.ok) throw new Error(`HTTP ${res.status}`)
  return res.json()
}
