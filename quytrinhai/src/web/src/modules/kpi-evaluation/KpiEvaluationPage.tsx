import { useState } from 'react'
import { evaluateKpi, exportKpiPdf } from '@/lib/api'
import type { KpiEvaluationRequest, KpiEvaluationResult, KpiResult } from '@/lib/api'

const SAMPLE: KpiEvaluationRequest = {
  employeeName: 'Nguyen Van A',
  period: 'Q1 2025',
  kpis: [
    { name: 'Sales Revenue', target: 100000, actual: 87000, unit: 'VND (million)' },
    { name: 'Customer Satisfaction', target: 4.5, actual: 4.2, unit: 'score /5' },
    { name: 'New Clients', target: 10, actual: 12, unit: 'clients' },
  ],
}

function statusColor(status: KpiResult['status']) {
  if (status === 'Exceeded Target') return 'text-green-600 dark:text-green-400'
  if (status === 'Met Target') return 'text-yellow-600 dark:text-yellow-400'
  return 'text-red-600 dark:text-red-400'
}

function statusBadge(status: KpiResult['status']) {
  const base = 'inline-block px-2 py-0.5 rounded text-xs font-medium'
  if (status === 'Exceeded Target') return `${base} bg-green-100 text-green-700 dark:bg-green-900/40 dark:text-green-300`
  if (status === 'Met Target') return `${base} bg-yellow-100 text-yellow-700 dark:bg-yellow-900/40 dark:text-yellow-300`
  return `${base} bg-red-100 text-red-700 dark:bg-red-900/40 dark:text-red-300`
}

function ratingColor(rating: KpiEvaluationResult['rating']) {
  if (rating === 'Excellent') return 'text-green-600 dark:text-green-400'
  if (rating === 'Good') return 'text-blue-600 dark:text-blue-400'
  if (rating === 'Needs Improvement') return 'text-yellow-600 dark:text-yellow-400'
  return 'text-red-600 dark:text-red-400'
}

export default function KpiEvaluationPage() {
  const [inputJson, setInputJson] = useState(JSON.stringify(SAMPLE, null, 2))
  const [result, setResult] = useState<KpiEvaluationResult | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [parseError, setParseError] = useState<string | null>(null)

  const handleEvaluate = async () => {
    setParseError(null)
    let request: KpiEvaluationRequest
    try {
      request = JSON.parse(inputJson) as KpiEvaluationRequest
    } catch {
      setParseError('Invalid JSON — fix the input before evaluating.')
      return
    }

    setLoading(true)
    setError(null)
    setResult(null)
    try {
      const data = await evaluateKpi(request)
      setResult(data)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Evaluation failed')
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="min-h-full bg-gray-50 dark:bg-gray-950 text-gray-900 dark:text-gray-100">
      <div className="max-w-5xl mx-auto px-6 py-10 space-y-8">
        <div>
          <h1 className="text-2xl font-bold">KPI Evaluation</h1>
          <p className="text-sm text-gray-500 mt-1">
            Paste employee KPI data as JSON — the AI evaluates performance and returns a structured report.
          </p>
        </div>

        {/* Input panel */}
        <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6 space-y-4">
          <div className="flex items-center justify-between">
            <label className="text-sm font-medium">KPI Input (JSON)</label>
            <button
              onClick={() => setInputJson(JSON.stringify(SAMPLE, null, 2))}
              className="text-xs text-blue-600 dark:text-blue-400 hover:underline"
            >
              Reset to sample
            </button>
          </div>
          <textarea
            value={inputJson}
            onChange={(e) => { setInputJson(e.target.value); setParseError(null) }}
            rows={14}
            className="w-full font-mono text-sm bg-gray-50 dark:bg-gray-950 border border-gray-200 dark:border-gray-700 rounded-lg p-3 resize-y focus:outline-none focus:ring-2 focus:ring-blue-500"
          />
          {parseError && (
            <p className="text-sm text-red-600 dark:text-red-400">{parseError}</p>
          )}
          <button
            onClick={handleEvaluate}
            disabled={loading}
            className="w-full py-2.5 rounded-lg bg-blue-600 hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed text-white font-medium text-sm transition-colors"
          >
            {loading ? 'AI is evaluating… (10–20 seconds)' : 'Evaluate KPIs'}
          </button>
        </div>

        {/* Loading */}
        {loading && (
          <div className="flex items-center gap-3 text-sm text-gray-500">
            <svg className="animate-spin h-4 w-4 text-blue-500" fill="none" viewBox="0 0 24 24">
              <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
              <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z" />
            </svg>
            Waiting for AI response — llama3 is processing locally…
          </div>
        )}

        {/* Error */}
        {error && (
          <div className="bg-red-50 dark:bg-red-950/40 border border-red-200 dark:border-red-800 rounded-xl p-4 text-sm text-red-700 dark:text-red-300">
            <strong>Error:</strong> {error}
          </div>
        )}

        {/* Result */}
        {result && <ResultPanel result={result} />}
      </div>
    </div>
  )
}

function ResultPanel({ result }: { result: KpiEvaluationResult }) {
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState<string | null>(null)

  const handleExport = async () => {
    setExporting(true)
    setExportError(null)
    try {
      await exportKpiPdf(result)
    } catch (e) {
      setExportError(e instanceof Error ? e.message : 'Export failed')
    } finally {
      setExporting(false)
    }
  }

  return (
    <div className="space-y-6">
      {/* Header card */}
      <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <h2 className="text-xl font-bold">{result.employeeName}</h2>
            <p className="text-sm text-gray-500">{result.period}</p>
          </div>
          <div className="flex items-start gap-4">
            <button
              onClick={handleExport}
              disabled={exporting}
              className="px-4 py-2 rounded-lg bg-gray-800 hover:bg-gray-700 dark:bg-gray-700 dark:hover:bg-gray-600 disabled:opacity-50 disabled:cursor-not-allowed text-white text-sm font-medium transition-colors"
            >
              {exporting ? 'Exporting…' : 'Export PDF'}
            </button>
            <div className="text-right">
              <div className="text-3xl font-bold">{result.overallScore}<span className="text-base font-normal text-gray-400">/100</span></div>
              <div className={`text-sm font-semibold ${ratingColor(result.rating)}`}>{result.rating}</div>
            </div>
          </div>
        </div>
        {exportError && (
          <p className="mt-3 text-sm text-red-600 dark:text-red-400">{exportError}</p>
        )}
        <p className="mt-4 text-sm text-gray-600 dark:text-gray-400 leading-relaxed">{result.summary}</p>
      </div>

      {/* KPI table */}
      <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 overflow-hidden">
        <div className="px-6 py-4 border-b border-gray-100 dark:border-gray-800">
          <h3 className="font-semibold text-sm">KPI Breakdown</h3>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="bg-gray-50 dark:bg-gray-800/50 text-gray-500 text-xs uppercase tracking-wide">
                <th className="px-6 py-3 text-left">KPI</th>
                <th className="px-6 py-3 text-right">Target</th>
                <th className="px-6 py-3 text-right">Actual</th>
                <th className="px-6 py-3 text-right">Achievement</th>
                <th className="px-6 py-3 text-left">Status</th>
                <th className="px-6 py-3 text-left">Comment</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-gray-100 dark:divide-gray-800">
              {result.kpiResults.map((kpi) => (
                <tr key={kpi.name} className="hover:bg-gray-50 dark:hover:bg-gray-800/30 transition-colors">
                  <td className="px-6 py-4 font-medium">{kpi.name}</td>
                  <td className="px-6 py-4 text-right text-gray-500">{kpi.target.toLocaleString()}</td>
                  <td className="px-6 py-4 text-right font-medium">{kpi.actual.toLocaleString()}</td>
                  <td className={`px-6 py-4 text-right font-bold ${statusColor(kpi.status)}`}>
                    {kpi.achievementPercent}%
                  </td>
                  <td className="px-6 py-4">
                    <span className={statusBadge(kpi.status)}>{kpi.status}</span>
                  </td>
                  <td className="px-6 py-4 text-gray-500 max-w-xs">{kpi.comment}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {/* Recommendations */}
      <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6">
        <h3 className="font-semibold text-sm mb-3">Recommendations</h3>
        <ul className="space-y-2">
          {result.recommendations.map((rec, i) => (
            <li key={i} className="flex gap-2 text-sm text-gray-600 dark:text-gray-400">
              <span className="text-blue-500 font-bold shrink-0">•</span>
              {rec}
            </li>
          ))}
        </ul>
      </div>
    </div>
  )
}
