import { useCallback, useRef, useState } from 'react'
import { postResearchStream, type ResearchStep } from '@/lib/api'

export default function ResearchPage() {
  const [question, setQuestion] = useState('')
  const [steps, setSteps] = useState<ResearchStep[]>([])
  const [isRunning, setIsRunning] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState(false)
  const abortRef = useRef<AbortController | null>(null)

  const handleSubmit = useCallback(async () => {
    if (!question.trim() || isRunning) return

    abortRef.current?.abort()
    const ctrl = new AbortController()
    abortRef.current = ctrl

    setSteps([])
    setError(null)
    setDone(false)
    setIsRunning(true)

    try {
      await postResearchStream(
        question.trim(),
        (step) => setSteps((prev) => [...prev, step]),
        () => { setIsRunning(false); setDone(true) },
        (msg) => { setError(msg); setIsRunning(false) },
        ctrl.signal,
      )
    } catch (e) {
      if (e instanceof Error && e.name !== 'AbortError') {
        setError(e.message)
        setIsRunning(false)
      }
    }
  }, [question, isRunning])

  const handleCancel = useCallback(() => {
    abortRef.current?.abort()
    setIsRunning(false)
  }, [])

  const finalAnswer = steps.find((s) => s.stepType === 'finalAnswer')
  const reasoningSteps = steps.filter((s) => s.stepType !== 'finalAnswer')

  return (
    <div className="max-w-3xl mx-auto px-6 py-8 space-y-6">
      <div>
        <h1 className="text-2xl font-semibold text-gray-900 dark:text-gray-100">
          Research Agent
        </h1>
        <p className="mt-1 text-sm text-gray-500 dark:text-gray-400">
          Ask a business question. The agent searches your documents and contract
          facts step by step before answering.
        </p>
      </div>

      {/* Question input */}
      <div className="space-y-3">
        <textarea
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && (e.metaKey || e.ctrlKey)) handleSubmit()
          }}
          placeholder="e.g. What are our SLA obligations and what are the penalties for breach?"
          rows={3}
          disabled={isRunning}
          className="w-full rounded-lg border border-gray-300 dark:border-gray-700 bg-white dark:bg-gray-900 px-4 py-3 text-sm text-gray-900 dark:text-gray-100 placeholder-gray-400 dark:placeholder-gray-500 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50 resize-none"
        />
        <div className="flex gap-2">
          <button
            onClick={handleSubmit}
            disabled={!question.trim() || isRunning}
            className="px-4 py-2 rounded-lg bg-blue-600 hover:bg-blue-700 disabled:bg-blue-300 dark:disabled:bg-blue-900 text-white text-sm font-medium transition-colors"
          >
            {isRunning ? 'Researching…' : 'Research'}
          </button>
          {isRunning && (
            <button
              onClick={handleCancel}
              className="px-4 py-2 rounded-lg border border-gray-300 dark:border-gray-600 text-sm text-gray-600 dark:text-gray-400 hover:bg-gray-100 dark:hover:bg-gray-800 transition-colors"
            >
              Cancel
            </button>
          )}
        </div>
      </div>

      {/* Error */}
      {error && (
        <div className="rounded-lg border border-red-200 dark:border-red-900 bg-red-50 dark:bg-red-950/30 px-4 py-3 text-sm text-red-700 dark:text-red-400">
          {error}
        </div>
      )}

      {/* Reasoning trace */}
      {reasoningSteps.length > 0 && (
        <div className="space-y-2">
          <h2 className="text-xs font-semibold uppercase tracking-wide text-gray-400 dark:text-gray-500">
            Reasoning trace
          </h2>
          <div className="space-y-2">
            {reasoningSteps.map((step, i) => (
              <StepCard key={i} step={step} />
            ))}
            {isRunning && <ThinkingIndicator />}
          </div>
        </div>
      )}

      {/* Final answer */}
      {finalAnswer && (
        <div className="rounded-lg border border-green-200 dark:border-green-900 bg-green-50 dark:bg-green-950/30 p-4 space-y-2">
          <div className="text-xs font-semibold uppercase tracking-wide text-green-600 dark:text-green-400">
            Final Answer
          </div>
          <p className="text-sm text-gray-900 dark:text-gray-100 whitespace-pre-wrap leading-relaxed">
            {finalAnswer.text}
          </p>
        </div>
      )}

      {/* Empty state */}
      {!isRunning && !done && steps.length === 0 && !error && (
        <div className="text-center py-16 text-gray-400 dark:text-gray-600 text-sm">
          Ask a question about your uploaded documents or contracts.
        </div>
      )}
    </div>
  )
}

function StepCard({ step }: { step: ResearchStep }) {
  const [expanded, setExpanded] = useState(true)

  if (step.stepType === 'thought') {
    return (
      <div className="flex gap-3 items-start">
        <span className="mt-0.5 shrink-0 text-xs font-medium text-gray-400 dark:text-gray-500 w-20 text-right">
          Thought
        </span>
        <p className="text-sm italic text-gray-600 dark:text-gray-400">{step.text}</p>
      </div>
    )
  }

  if (step.stepType === 'action') {
    return (
      <div className="flex gap-3 items-center">
        <span className="shrink-0 text-xs font-medium text-gray-400 dark:text-gray-500 w-20 text-right">
          Action
        </span>
        <div className="flex items-center gap-2 rounded-full bg-blue-100 dark:bg-blue-950/50 border border-blue-200 dark:border-blue-900 px-3 py-1">
          <span className="text-xs font-semibold text-blue-700 dark:text-blue-400">
            {step.tool}
          </span>
          <span className="text-xs text-blue-600 dark:text-blue-300 truncate max-w-xs">
            {step.input}
          </span>
        </div>
      </div>
    )
  }

  if (step.stepType === 'observation') {
    return (
      <div className="flex gap-3 items-start">
        <span className="mt-0.5 shrink-0 text-xs font-medium text-gray-400 dark:text-gray-500 w-20 text-right">
          Found
        </span>
        <div className="flex-1 min-w-0">
          <button
            onClick={() => setExpanded((v) => !v)}
            className="text-xs text-gray-500 dark:text-gray-400 hover:text-gray-700 dark:hover:text-gray-200 transition-colors"
          >
            {expanded ? 'Hide results' : 'Show results'}
          </button>
          {expanded && (
            <pre className="mt-1 text-xs text-gray-600 dark:text-gray-400 whitespace-pre-wrap bg-gray-50 dark:bg-gray-900 rounded border border-gray-200 dark:border-gray-800 p-2 max-h-48 overflow-y-auto font-mono">
              {step.text}
            </pre>
          )}
        </div>
      </div>
    )
  }

  return null
}

function ThinkingIndicator() {
  return (
    <div className="flex gap-3 items-center">
      <span className="shrink-0 text-xs font-medium text-gray-400 dark:text-gray-500 w-20 text-right" />
      <div className="flex gap-1">
        {[0, 1, 2].map((i) => (
          <div
            key={i}
            className="w-1.5 h-1.5 rounded-full bg-gray-400 dark:bg-gray-600 animate-bounce"
            style={{ animationDelay: `${i * 150}ms` }}
          />
        ))}
      </div>
    </div>
  )
}
