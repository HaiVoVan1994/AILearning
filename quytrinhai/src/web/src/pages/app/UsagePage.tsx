import { useEffect, useState } from 'react'
import { getUsage } from '@/lib/api'
import type { UsageSummary } from '@/lib/api'

const MODULE_LABELS: Record<string, string> = {
  'chat':           'Chat',
  'document-qa':    'Document Q&A',
  'kpi':            'KPI Evaluation',
  'invoice':        'Invoice OCR',
  'hr-screening':   'HR Screening',
  'contracts':      'Contract Review',
  'contract-qa':    'Contract Q&A',
  'contract-memory':'Contract Memory',
  'research':       'Research Agent',
  'support':        'Support Triage',
  'vendor-risk':    'Vendor Risk Check',
}

function fmtTokens(n: number): string {
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(1)}M`
  if (n >= 1_000)     return `${(n / 1_000).toFixed(1)}K`
  return n.toString()
}

function fmtCost(n: number): string {
  if (n === 0) return '$0.00'
  if (n < 0.01) return '<$0.01'
  return `$${n.toFixed(4)}`
}

export default function UsagePage() {
  const [usage, setUsage]   = useState<UsageSummary | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError]   = useState<string | null>(null)

  useEffect(() => {
    getUsage()
      .then(setUsage)
      .catch((e: Error) => setError(e.message))
      .finally(() => setLoading(false))
  }, [])

  if (loading) return <div className="p-8 text-sm text-gray-400">Loading…</div>
  if (error)   return <div className="p-8 text-sm text-red-500">{error}</div>
  if (!usage)  return null

  const totalTokens = usage.totalInputTokens + usage.totalOutputTokens
  const maxModuleTokens = Math.max(...usage.byModule.map(m => m.inputTokens + m.outputTokens), 1)
  const maxDayTokens    = Math.max(...usage.byDay.map(d => d.inputTokens + d.outputTokens), 1)

  return (
    <div className="p-8 max-w-4xl mx-auto space-y-8">
      {/* Header */}
      <div>
        <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">Usage Dashboard</h1>
        <p className="text-sm text-gray-500 mt-0.5">
          Last {usage.periodDays} days · Est. production cost uses Claude Sonnet pricing ($3/$15 per 1M tokens)
        </p>
      </div>

      {/* Summary cards */}
      <div className="grid grid-cols-3 gap-4">
        <StatCard
          label="AI Calls"
          value={usage.totalCalls.toLocaleString()}
          sub="requests to LLM"
        />
        <StatCard
          label="Total Tokens"
          value={fmtTokens(totalTokens)}
          sub={`${fmtTokens(usage.totalInputTokens)} in · ${fmtTokens(usage.totalOutputTokens)} out`}
        />
        <StatCard
          label="Est. Prod Cost"
          value={fmtCost(usage.estimatedProdCostUsd)}
          sub="if running on Claude API"
          highlight
        />
      </div>

      {/* Daily activity chart */}
      <section className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5">
        <p className="text-sm font-semibold text-gray-900 dark:text-gray-100 mb-4">
          Daily Activity
        </p>
        {usage.byDay.length === 0 ? (
          <p className="text-sm text-gray-400">No activity in the last {usage.periodDays} days.</p>
        ) : (
          <div className="space-y-2">
            {/* Bar chart */}
            <div className="flex items-end gap-px h-24">
              {usage.byDay.map(d => {
                const pct = Math.max(4, ((d.inputTokens + d.outputTokens) / maxDayTokens) * 100)
                return (
                  <div
                    key={d.date}
                    className="flex-1 group relative"
                    style={{ height: '100%', display: 'flex', alignItems: 'flex-end' }}
                  >
                    <div
                      className="w-full bg-blue-400 dark:bg-blue-600 rounded-t-sm hover:bg-blue-500 dark:hover:bg-blue-500 transition-colors"
                      style={{ height: `${pct}%` }}
                    />
                    <div className="absolute bottom-full left-1/2 -translate-x-1/2 mb-1 hidden group-hover:block z-10">
                      <div className="bg-gray-900 dark:bg-gray-100 text-white dark:text-gray-900 text-[10px] rounded px-1.5 py-0.5 whitespace-nowrap">
                        {d.date}<br />{fmtTokens(d.inputTokens + d.outputTokens)} tokens · {d.calls} calls
                      </div>
                    </div>
                  </div>
                )
              })}
            </div>
            {/* x-axis: first and last date */}
            <div className="flex justify-between text-[10px] text-gray-400">
              <span>{usage.byDay[0]?.date}</span>
              <span>{usage.byDay[usage.byDay.length - 1]?.date}</span>
            </div>
          </div>
        )}
      </section>

      {/* By-module breakdown */}
      <section className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5">
        <p className="text-sm font-semibold text-gray-900 dark:text-gray-100 mb-4">
          By Module
        </p>
        {usage.byModule.length === 0 ? (
          <p className="text-sm text-gray-400">No module usage recorded.</p>
        ) : (
          <div className="space-y-3">
            {usage.byModule.map(m => {
              const tokens = m.inputTokens + m.outputTokens
              const pct = (tokens / maxModuleTokens) * 100
              return (
                <div key={m.module}>
                  <div className="flex items-center justify-between mb-1">
                    <div className="flex items-center gap-3 min-w-0">
                      <span className="text-sm text-gray-700 dark:text-gray-300 truncate">
                        {MODULE_LABELS[m.module] ?? m.module}
                      </span>
                      <span className="text-xs text-gray-400 shrink-0">{m.calls} calls</span>
                    </div>
                    <div className="flex items-center gap-4 shrink-0 ml-4">
                      <span className="text-xs text-gray-500 dark:text-gray-400 tabular-nums">
                        {fmtTokens(tokens)} tokens
                      </span>
                      <span className="text-xs font-medium text-gray-700 dark:text-gray-300 tabular-nums w-16 text-right">
                        {fmtCost(m.estimatedCostUsd)}
                      </span>
                    </div>
                  </div>
                  <div className="w-full h-1.5 bg-gray-100 dark:bg-gray-800 rounded-full overflow-hidden">
                    <div
                      className="h-1.5 bg-blue-500 rounded-full transition-all duration-500"
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                  <div className="flex gap-4 mt-0.5">
                    <span className="text-[10px] text-gray-400">{fmtTokens(m.inputTokens)} in</span>
                    <span className="text-[10px] text-gray-400">{fmtTokens(m.outputTokens)} out</span>
                  </div>
                </div>
              )
            })}
          </div>
        )}
      </section>

      {/* Cost note */}
      <p className="text-xs text-gray-400 dark:text-gray-600">
        Dev usage runs on Ollama (free). Production cost estimate assumes Claude Sonnet 4:
        $3.00/1M input tokens · $15.00/1M output tokens. Actual cost varies by model selection.
      </p>
    </div>
  )
}

function StatCard({
  label, value, sub, highlight = false,
}: {
  label: string
  value: string
  sub: string
  highlight?: boolean
}) {
  return (
    <div className={`rounded-xl border p-5 ${
      highlight
        ? 'bg-blue-50 dark:bg-blue-950/30 border-blue-200 dark:border-blue-800'
        : 'bg-white dark:bg-gray-900 border-gray-200 dark:border-gray-800'
    }`}>
      <p className="text-xs text-gray-500 dark:text-gray-400">{label}</p>
      <p className={`text-2xl font-bold mt-1 ${
        highlight ? 'text-blue-700 dark:text-blue-300' : 'text-gray-900 dark:text-gray-100'
      }`}>
        {value}
      </p>
      <p className="text-xs text-gray-400 mt-0.5">{sub}</p>
    </div>
  )
}
