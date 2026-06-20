import { useCallback, useEffect, useState } from 'react'
import {
  triageTicket,
  listPendingTickets,
  resolveTicket,
  type TriageResponse,
  type PendingTicketResponse,
} from '@/lib/api'

export default function SupportPage() {
  const [customerName, setCustomerName] = useState('')
  const [message, setMessage] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [lastResult, setLastResult] = useState<TriageResponse | null>(null)

  const [pendingTickets, setPendingTickets] = useState<PendingTicketResponse[]>([])
  const [isLoadingQueue, setIsLoadingQueue] = useState(false)
  const [resolveTexts, setResolveTexts] = useState<Record<string, string>>({})
  const [resolvingId, setResolvingId] = useState<string | null>(null)
  const [resolveErrors, setResolveErrors] = useState<Record<string, string>>({})

  const loadPending = useCallback(async () => {
    setIsLoadingQueue(true)
    try {
      const tickets = await listPendingTickets()
      setPendingTickets(tickets)
      setResolveTexts((prev) => {
        const next = { ...prev }
        for (const t of tickets) {
          if (!next[t.ticketId]) next[t.ticketId] = t.suggestedResponse
        }
        return next
      })
    } catch {
      // silently fail — queue is non-critical
    } finally {
      setIsLoadingQueue(false)
    }
  }, [])

  useEffect(() => { void loadPending() }, [loadPending])

  const handleSubmit = useCallback(async () => {
    if (!customerName.trim() || !message.trim() || isSubmitting) return
    setIsSubmitting(true)
    setSubmitError(null)
    setLastResult(null)
    try {
      const result = await triageTicket(customerName.trim(), message.trim())
      setLastResult(result)
      if (result.status === 'pending_review') void loadPending()
    } catch (e) {
      setSubmitError(e instanceof Error ? e.message : 'Unknown error')
    } finally {
      setIsSubmitting(false)
    }
  }, [customerName, message, isSubmitting, loadPending])

  const handleResolve = useCallback(async (ticketId: string) => {
    const text = resolveTexts[ticketId]?.trim()
    if (!text || resolvingId) return
    setResolvingId(ticketId)
    setResolveErrors((prev) => ({ ...prev, [ticketId]: '' }))
    try {
      await resolveTicket(ticketId, text)
      setPendingTickets((prev) => prev.filter((t) => t.ticketId !== ticketId))
    } catch (e) {
      setResolveErrors((prev) => ({
        ...prev,
        [ticketId]: e instanceof Error ? e.message : 'Unknown error',
      }))
    } finally {
      setResolvingId(null)
    }
  }, [resolveTexts, resolvingId])

  return (
    <div className="flex h-full divide-x divide-gray-200 dark:divide-gray-800">
      {/* Left: Submit panel */}
      <div className="w-[420px] shrink-0 flex flex-col overflow-y-auto">
        <div className="px-6 py-6 space-y-5 flex-1">
          <div>
            <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">
              Support Triage
            </h1>
            <p className="mt-1 text-sm text-gray-500 dark:text-gray-400">
              Submit a ticket. High-confidence issues are auto-resolved; uncertain ones
              go to the review queue for a human.
            </p>
          </div>

          <div className="space-y-3">
            <input
              type="text"
              value={customerName}
              onChange={(e) => setCustomerName(e.target.value)}
              placeholder="Customer name"
              disabled={isSubmitting}
              className="w-full rounded-lg border border-gray-300 dark:border-gray-700 bg-white dark:bg-gray-900 px-3 py-2 text-sm text-gray-900 dark:text-gray-100 placeholder-gray-400 dark:placeholder-gray-500 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50"
            />
            <textarea
              value={message}
              onChange={(e) => setMessage(e.target.value)}
              onKeyDown={(e) => { if (e.key === 'Enter' && (e.metaKey || e.ctrlKey)) void handleSubmit() }}
              placeholder="Describe the issue…"
              rows={5}
              disabled={isSubmitting}
              className="w-full rounded-lg border border-gray-300 dark:border-gray-700 bg-white dark:bg-gray-900 px-3 py-2 text-sm text-gray-900 dark:text-gray-100 placeholder-gray-400 dark:placeholder-gray-500 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50 resize-none"
            />
            <button
              onClick={() => void handleSubmit()}
              disabled={!customerName.trim() || !message.trim() || isSubmitting}
              className="w-full py-2 rounded-lg bg-blue-600 hover:bg-blue-700 disabled:bg-blue-300 dark:disabled:bg-blue-900 text-white text-sm font-medium transition-colors"
            >
              {isSubmitting ? 'Analysing…' : 'Submit Ticket'}
            </button>
          </div>

          {submitError && (
            <div className="rounded-lg border border-red-200 dark:border-red-900 bg-red-50 dark:bg-red-950/30 px-4 py-3 text-sm text-red-700 dark:text-red-400">
              {submitError}
            </div>
          )}

          {lastResult && <TriageResultCard result={lastResult} />}
        </div>
      </div>

      {/* Right: Review queue */}
      <div className="flex-1 flex flex-col overflow-hidden">
        <div className="px-6 py-4 border-b border-gray-200 dark:border-gray-800 flex items-center justify-between shrink-0">
          <div className="flex items-center gap-2">
            <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100">
              Pending Review
            </h2>
            {pendingTickets.length > 0 && (
              <span className="inline-flex items-center justify-center w-5 h-5 rounded-full bg-amber-500 text-white text-xs font-bold">
                {pendingTickets.length}
              </span>
            )}
          </div>
          <button
            onClick={() => void loadPending()}
            disabled={isLoadingQueue}
            className="text-xs text-gray-500 dark:text-gray-400 hover:text-gray-700 dark:hover:text-gray-200 disabled:opacity-40 transition-colors"
          >
            {isLoadingQueue ? 'Loading…' : 'Refresh'}
          </button>
        </div>

        <div className="flex-1 overflow-y-auto px-6 py-4 space-y-4">
          {!isLoadingQueue && pendingTickets.length === 0 && (
            <div className="text-center py-16 text-gray-400 dark:text-gray-600 text-sm">
              No tickets pending review. High-confidence tickets are auto-resolved.
            </div>
          )}

          {pendingTickets.map((ticket) => (
            <PendingTicketCard
              key={ticket.ticketId}
              ticket={ticket}
              responseText={resolveTexts[ticket.ticketId] ?? ''}
              onResponseChange={(text) =>
                setResolveTexts((prev) => ({ ...prev, [ticket.ticketId]: text }))
              }
              onResolve={() => void handleResolve(ticket.ticketId)}
              isResolving={resolvingId === ticket.ticketId}
              error={resolveErrors[ticket.ticketId]}
            />
          ))}
        </div>
      </div>
    </div>
  )
}

function TriageResultCard({ result }: { result: TriageResponse }) {
  const isAuto = result.status === 'auto_resolved'
  return (
    <div
      className={`rounded-lg border p-4 space-y-3 ${
        isAuto
          ? 'border-green-200 dark:border-green-900 bg-green-50 dark:bg-green-950/30'
          : 'border-amber-200 dark:border-amber-900 bg-amber-50 dark:bg-amber-950/30'
      }`}
    >
      <div className="flex items-center justify-between">
        <span
          className={`text-xs font-semibold uppercase tracking-wide ${
            isAuto ? 'text-green-600 dark:text-green-400' : 'text-amber-600 dark:text-amber-400'
          }`}
        >
          {isAuto ? 'Auto-resolved' : 'Sent to review queue'}
        </span>
        <div className="flex items-center gap-2">
          <PriorityBadge priority={result.priority} />
          <CategoryBadge category={result.category} />
        </div>
      </div>

      <ConfidenceBar confidence={result.confidence} />

      {isAuto && result.finalResponse && (
        <div className="space-y-1">
          <p className="text-xs font-medium text-gray-500 dark:text-gray-400">Response sent:</p>
          <p className="text-sm text-gray-800 dark:text-gray-200 whitespace-pre-wrap leading-relaxed">
            {result.finalResponse}
          </p>
        </div>
      )}

      {!isAuto && (
        <p className="text-sm text-amber-700 dark:text-amber-300">
          Confidence was {result.confidence}% — below the 75% threshold. A human will review
          the suggested response before it is sent.
        </p>
      )}
    </div>
  )
}

function PendingTicketCard({
  ticket,
  responseText,
  onResponseChange,
  onResolve,
  isResolving,
  error,
}: {
  ticket: PendingTicketResponse
  responseText: string
  onResponseChange: (text: string) => void
  onResolve: () => void
  isResolving: boolean
  error?: string
}) {
  return (
    <div className="rounded-lg border border-gray-200 dark:border-gray-700 bg-white dark:bg-gray-900 overflow-hidden">
      {/* Ticket header */}
      <div className="px-4 py-3 border-b border-gray-100 dark:border-gray-800 flex items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-sm font-medium text-gray-900 dark:text-gray-100 truncate">
            {ticket.customerName}
          </p>
          <p className="text-xs text-gray-500 dark:text-gray-400 mt-0.5 line-clamp-2">
            {ticket.message}
          </p>
        </div>
        <div className="flex items-center gap-1.5 shrink-0">
          <PriorityBadge priority={ticket.priority} />
          <CategoryBadge category={ticket.category} />
        </div>
      </div>

      {/* Confidence + suggested response */}
      <div className="px-4 py-3 space-y-3">
        <ConfidenceBar confidence={ticket.confidence} />

        <div className="space-y-1">
          <p className="text-xs font-medium text-gray-500 dark:text-gray-400">
            Suggested response — edit or approve as-is:
          </p>
          <textarea
            value={responseText}
            onChange={(e) => onResponseChange(e.target.value)}
            disabled={isResolving}
            rows={4}
            className="w-full rounded border border-gray-200 dark:border-gray-700 bg-gray-50 dark:bg-gray-800 px-3 py-2 text-sm text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50 resize-none"
          />
        </div>

        {error && (
          <p className="text-xs text-red-600 dark:text-red-400">{error}</p>
        )}

        <button
          onClick={onResolve}
          disabled={!responseText.trim() || isResolving}
          className="w-full py-1.5 rounded bg-blue-600 hover:bg-blue-700 disabled:bg-blue-300 dark:disabled:bg-blue-900 text-white text-sm font-medium transition-colors"
        >
          {isResolving ? 'Sending…' : 'Send Response'}
        </button>
      </div>
    </div>
  )
}

function ConfidenceBar({ confidence }: { confidence: number }) {
  const color =
    confidence >= 75 ? 'bg-green-500' : confidence >= 50 ? 'bg-amber-500' : 'bg-red-500'
  return (
    <div className="space-y-1">
      <div className="flex justify-between text-xs text-gray-500 dark:text-gray-400">
        <span>AI confidence</span>
        <span className="font-medium">{confidence}%</span>
      </div>
      <div className="h-1.5 rounded-full bg-gray-200 dark:bg-gray-700 overflow-hidden">
        <div className={`h-full rounded-full ${color} transition-all`} style={{ width: `${confidence}%` }} />
      </div>
    </div>
  )
}

function PriorityBadge({ priority }: { priority: string }) {
  const styles: Record<string, string> = {
    critical: 'bg-red-100 dark:bg-red-950/50 text-red-700 dark:text-red-400 border-red-200 dark:border-red-900',
    high: 'bg-orange-100 dark:bg-orange-950/50 text-orange-700 dark:text-orange-400 border-orange-200 dark:border-orange-900',
    medium: 'bg-yellow-100 dark:bg-yellow-950/50 text-yellow-700 dark:text-yellow-500 border-yellow-200 dark:border-yellow-900',
    low: 'bg-gray-100 dark:bg-gray-800 text-gray-600 dark:text-gray-400 border-gray-200 dark:border-gray-700',
  }
  return (
    <span className={`inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium border ${styles[priority] ?? styles.low}`}>
      {priority}
    </span>
  )
}

function CategoryBadge({ category }: { category: string }) {
  return (
    <span className="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium border border-blue-200 dark:border-blue-900 bg-blue-50 dark:bg-blue-950/30 text-blue-700 dark:text-blue-400">
      {category}
    </span>
  )
}
