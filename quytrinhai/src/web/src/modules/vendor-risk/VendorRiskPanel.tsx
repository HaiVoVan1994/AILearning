import { useState, useRef } from 'react'
import { postVendorRiskStream } from '@/lib/api'
import type { VendorRiskStep, VendorRiskResult } from '@/lib/api'

const AGENT_LABELS: Record<string, string> = {
  all: 'Orchestrator',
  contract: 'Contract Agent',
  invoice: 'Invoice Agent',
  search: 'Search Agent',
  orchestrator: 'Orchestrator',
}

const RISK_COLORS: Record<string, string> = {
  low:      'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400',
  medium:   'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400',
  high:     'bg-orange-100 text-orange-800 dark:bg-orange-900/30 dark:text-orange-400',
  critical: 'bg-red-100 text-red-800 dark:bg-red-900/30 dark:text-red-400',
}

const RISK_SCORE_BAR: Record<string, string> = {
  low:      'bg-green-500',
  medium:   'bg-yellow-500',
  high:     'bg-orange-500',
  critical: 'bg-red-500',
}

interface Props {
  vendorId: string
  vendorName: string
}

export default function VendorRiskPanel({ vendorId, vendorName }: Props) {
  const [running, setRunning]   = useState(false)
  const [steps, setSteps]       = useState<VendorRiskStep[]>([])
  const [result, setResult]     = useState<VendorRiskResult | null>(null)
  const [narrative, setNarrative] = useState('')
  const [error, setError]       = useState<string | null>(null)
  const abortRef = useRef<AbortController | null>(null)

  function reset() {
    setSteps([])
    setResult(null)
    setNarrative('')
    setError(null)
  }

  async function runRiskCheck() {
    abortRef.current?.abort()
    const ctrl = new AbortController()
    abortRef.current = ctrl

    reset()
    setRunning(true)

    try {
      await postVendorRiskStream(
        vendorId,
        (step) => setSteps((prev) => [...prev, step]),
        (res)  => setResult(res),
        (text) => setNarrative((prev) => prev + text),
        ()     => setRunning(false),
        (msg)  => { setError(msg); setRunning(false) },
        ctrl.signal,
      )
    } catch {
      // AbortError is expected on cancel
      setRunning(false)
    }
  }

  function cancel() {
    abortRef.current?.abort()
    setRunning(false)
  }

  return (
    <div className="space-y-6">
      {/* Header + action buttons */}
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100">AI Risk Check</h2>
          <p className="text-xs text-gray-500 mt-0.5">
            Runs 3 agents in parallel: contract terms, invoice history, document signals.
          </p>
        </div>
        <div className="flex gap-2">
          {running ? (
            <button
              onClick={cancel}
              className="text-xs px-3 py-1.5 border border-gray-300 dark:border-gray-700 text-gray-600 dark:text-gray-400 hover:bg-gray-50 dark:hover:bg-gray-800 rounded-lg transition-colors"
            >
              Cancel
            </button>
          ) : (
            <button
              onClick={runRiskCheck}
              className="text-xs px-3 py-1.5 bg-blue-600 hover:bg-blue-700 text-white rounded-lg transition-colors font-medium"
            >
              {steps.length > 0 ? 'Run Again' : 'Run Risk Check'}
            </button>
          )}
        </div>
      </div>

      {/* Error */}
      {error && (
        <div className="p-3 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg text-sm text-red-700 dark:text-red-400">
          {error}
        </div>
      )}

      {/* Agent progress steps */}
      {steps.length > 0 && (
        <div className="space-y-2">
          <p className="text-xs font-medium text-gray-500 dark:text-gray-400 uppercase tracking-wider">
            Agent Progress
          </p>
          <div className="space-y-1.5">
            {steps.map((step, i) => (
              <div
                key={i}
                className="flex items-start gap-3 p-2.5 rounded-lg bg-gray-50 dark:bg-gray-900 border border-gray-100 dark:border-gray-800"
              >
                <StepIcon stepType={step.stepType} />
                <div className="min-w-0">
                  <p className="text-xs font-medium text-gray-700 dark:text-gray-300">
                    {AGENT_LABELS[step.agentName] ?? step.agentName}
                  </p>
                  <p className="text-xs text-gray-500 dark:text-gray-400 mt-0.5 break-words">
                    {step.text}
                  </p>
                </div>
              </div>
            ))}
            {running && !result && (
              <div className="flex items-center gap-2 p-2.5 text-xs text-gray-400">
                <span className="inline-block w-3 h-3 border-2 border-blue-500 border-t-transparent rounded-full animate-spin" />
                Working...
              </div>
            )}
          </div>
        </div>
      )}

      {/* Risk score card */}
      {result && (
        <div className="p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 space-y-4">
          <div className="flex items-center justify-between">
            <div>
              <p className="text-xs text-gray-500 dark:text-gray-400">Risk Score</p>
              <p className="text-3xl font-bold text-gray-900 dark:text-gray-100 mt-0.5">
                {result.riskScore}
                <span className="text-lg font-normal text-gray-400">/100</span>
              </p>
            </div>
            <span className={`text-sm px-3 py-1 rounded-full font-semibold capitalize ${RISK_COLORS[result.riskLevel] ?? ''}`}>
              {result.riskLevel} risk
            </span>
          </div>

          {/* Score bar */}
          <div className="w-full h-2 bg-gray-100 dark:bg-gray-800 rounded-full overflow-hidden">
            <div
              className={`h-2 rounded-full transition-all duration-700 ${RISK_SCORE_BAR[result.riskLevel] ?? 'bg-gray-400'}`}
              style={{ width: `${result.riskScore}%` }}
            />
          </div>

          {/* Risk factors */}
          <div>
            <p className="text-xs font-medium text-gray-700 dark:text-gray-300 mb-2">Key Risk Factors</p>
            <ul className="space-y-1">
              {result.riskFactors.map((factor, i) => (
                <li key={i} className="flex items-start gap-2 text-xs text-gray-600 dark:text-gray-400">
                  <span className="mt-0.5 shrink-0 text-gray-400">•</span>
                  {factor}
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}

      {/* Streaming narrative */}
      {(narrative || (running && result)) && (
        <div className="space-y-2">
          <p className="text-xs font-medium text-gray-500 dark:text-gray-400 uppercase tracking-wider">
            Risk Analysis
          </p>
          <div className="p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800">
            <p className="text-sm text-gray-700 dark:text-gray-300 leading-relaxed whitespace-pre-wrap">
              {narrative}
              {running && result && (
                <span className="inline-block w-0.5 h-4 bg-gray-400 ml-0.5 animate-pulse align-text-bottom" />
              )}
            </p>
          </div>
        </div>
      )}

      {/* Empty state */}
      {!running && steps.length === 0 && (
        <div className="py-12 text-center">
          <p className="text-sm text-gray-400">
            Click <span className="font-medium">Run Risk Check</span> to analyse {vendorName} using 3 parallel AI agents.
          </p>
          <p className="text-xs text-gray-300 dark:text-gray-600 mt-1">
            Contract terms · Invoice history · Document signals
          </p>
        </div>
      )}
    </div>
  )
}

function StepIcon({ stepType }: { stepType: string }) {
  if (stepType === 'start') {
    return (
      <span className="mt-0.5 shrink-0 w-4 h-4 rounded-full bg-blue-100 dark:bg-blue-900/40 flex items-center justify-center text-blue-600 dark:text-blue-400 text-[9px] font-bold">
        ▶
      </span>
    )
  }
  if (stepType === 'agent_done') {
    return (
      <span className="mt-0.5 shrink-0 w-4 h-4 rounded-full bg-green-100 dark:bg-green-900/40 flex items-center justify-center text-green-600 dark:text-green-400 text-[9px] font-bold">
        ✓
      </span>
    )
  }
  return (
    <span className="mt-0.5 shrink-0 w-4 h-4 rounded-full bg-purple-100 dark:bg-purple-900/40 flex items-center justify-center text-purple-600 dark:text-purple-400 text-[9px] font-bold">
      ⚡
    </span>
  )
}
