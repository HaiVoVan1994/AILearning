import { useRef, useState } from 'react'
import { screenCandidates } from '@/lib/api'
import type { CandidateScore, HrScreeningResult } from '@/lib/api'

export default function HrScreeningPage() {
  const [jdText, setJdText] = useState('')
  const [cvFiles, setCvFiles] = useState<File[]>([])
  const [result, setResult] = useState<HrScreeningResult | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const fileInputRef = useRef<HTMLInputElement>(null)

  const addFiles = (incoming: FileList | null) => {
    if (!incoming) return
    const allowed = Array.from(incoming).filter(
      (f) => f.type === 'application/pdf' || f.type.startsWith('text/') || f.name.endsWith('.txt'),
    )
    setCvFiles((prev) => {
      const names = new Set(prev.map((f) => f.name))
      return [...prev, ...allowed.filter((f) => !names.has(f.name))].slice(0, 10)
    })
  }

  const removeFile = (name: string) =>
    setCvFiles((prev) => prev.filter((f) => f.name !== name))

  const handleScreen = async () => {
    if (!jdText.trim() || cvFiles.length === 0) return
    setLoading(true)
    setError(null)
    setResult(null)
    try {
      const data = await screenCandidates(jdText, cvFiles)
      setResult(data)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Screening failed')
    } finally {
      setLoading(false)
    }
  }

  const handleDrop = (e: React.DragEvent) => {
    e.preventDefault()
    addFiles(e.dataTransfer.files)
  }

  return (
    <div className="min-h-full bg-gray-50 dark:bg-gray-950 text-gray-900 dark:text-gray-100">
      <div className="max-w-4xl mx-auto px-6 py-10 space-y-8">
        <div>
          <h1 className="text-2xl font-bold">HR Candidate Screening</h1>
          <p className="text-sm text-gray-500 mt-1">
            Paste a job description, upload CVs (PDF or TXT, max 10) — AI evaluates and ranks every candidate.
          </p>
        </div>

        {/* Input panel */}
        <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6 space-y-5">
          {/* Job Description */}
          <div className="space-y-2">
            <label className="text-sm font-medium">Job Description</label>
            <textarea
              value={jdText}
              onChange={(e) => setJdText(e.target.value)}
              placeholder="Paste the job description here — title, responsibilities, required skills, qualifications…"
              rows={8}
              className="w-full rounded-lg border border-gray-200 dark:border-gray-700 bg-gray-50 dark:bg-gray-800 px-3 py-2 text-sm resize-y focus:outline-none focus:ring-2 focus:ring-blue-500"
            />
          </div>

          {/* CV Upload */}
          <div className="space-y-2">
            <label className="text-sm font-medium">
              Candidate CVs
              <span className="ml-2 text-xs text-gray-400 font-normal">PDF or TXT · max 10 files</span>
            </label>
            <div
              onClick={() => fileInputRef.current?.click()}
              onDrop={handleDrop}
              onDragOver={(e) => e.preventDefault()}
              className="border-2 border-dashed border-gray-300 dark:border-gray-700 rounded-lg px-6 py-8 text-center cursor-pointer hover:border-blue-400 dark:hover:border-blue-500 transition-colors"
            >
              <p className="text-sm font-medium">Click to upload or drag and drop</p>
              <p className="text-xs text-gray-400 mt-1">PDF, TXT</p>
            </div>
            <input
              ref={fileInputRef}
              type="file"
              accept=".pdf,.txt,application/pdf,text/plain"
              multiple
              className="hidden"
              onChange={(e) => addFiles(e.target.files)}
            />
            {cvFiles.length > 0 && (
              <ul className="space-y-1">
                {cvFiles.map((f) => (
                  <li key={f.name} className="flex items-center justify-between text-xs text-gray-600 dark:text-gray-400 bg-gray-50 dark:bg-gray-800 rounded px-3 py-1.5">
                    <span className="truncate">{f.name} — {(f.size / 1024).toFixed(0)} KB</span>
                    <button
                      onClick={() => removeFile(f.name)}
                      className="ml-3 text-gray-400 hover:text-red-500 transition-colors shrink-0"
                    >
                      ✕
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <button
            onClick={handleScreen}
            disabled={!jdText.trim() || cvFiles.length === 0 || loading}
            className="w-full py-2.5 rounded-lg bg-blue-600 hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed text-white font-medium text-sm transition-colors"
          >
            {loading
              ? `Evaluating ${cvFiles.length} candidate${cvFiles.length > 1 ? 's' : ''}…`
              : `Screen ${cvFiles.length > 0 ? cvFiles.length + ' ' : ''}Candidate${cvFiles.length !== 1 ? 's' : ''}`}
          </button>
        </div>

        {/* Loading */}
        {loading && (
          <div className="flex items-center gap-3 text-sm text-gray-500">
            <svg className="animate-spin h-4 w-4 text-blue-500" fill="none" viewBox="0 0 24 24">
              <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
              <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z" />
            </svg>
            llama3.1 is evaluating each CV against the job description — one AI call per candidate…
          </div>
        )}

        {/* Error */}
        {error && (
          <div className="bg-red-50 dark:bg-red-950/40 border border-red-200 dark:border-red-800 rounded-xl p-4 text-sm text-red-700 dark:text-red-300">
            <strong>Error:</strong> {error}
          </div>
        )}

        {/* Results */}
        {result && <ResultsPanel result={result} />}
      </div>
    </div>
  )
}

function ResultsPanel({ result }: { result: HrScreeningResult }) {
  return (
    <div className="space-y-4">
      <div className="flex items-center justify-between">
        <div>
          <h2 className="text-lg font-semibold">{result.jobTitle}</h2>
          <p className="text-sm text-gray-500">{result.totalCandidates} candidate{result.totalCandidates !== 1 ? 's' : ''} screened</p>
        </div>
      </div>
      {result.rankedCandidates.map((c, i) => (
        <CandidateCard key={c.candidateName + i} rank={i + 1} candidate={c} />
      ))}
    </div>
  )
}

function CandidateCard({ rank, candidate: c }: { rank: number; candidate: CandidateScore }) {
  const matchColors = {
    'Strong Match': 'bg-green-100 dark:bg-green-900/40 text-green-700 dark:text-green-300',
    'Good Match':   'bg-yellow-100 dark:bg-yellow-900/40 text-yellow-700 dark:text-yellow-300',
    'Weak Match':   'bg-red-100 dark:bg-red-900/40 text-red-700 dark:text-red-300',
  } as const

  const recColors: Record<string, string> = {
    'Advance to interview':   'bg-green-600 text-white',
    'Consider for interview': 'bg-yellow-500 text-white',
    'Not recommended':        'bg-gray-400 text-white',
  }

  const scoreColor =
    c.overallScore >= 75 ? 'text-green-600 dark:text-green-400' :
    c.overallScore >= 50 ? 'text-yellow-600 dark:text-yellow-400' :
    'text-red-500 dark:text-red-400'

  return (
    <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6 space-y-4">
      {/* Header row */}
      <div className="flex items-start gap-4">
        <div className="w-9 h-9 rounded-full bg-gray-100 dark:bg-gray-800 flex items-center justify-center text-sm font-bold text-gray-500 shrink-0">
          #{rank}
        </div>
        <div className="flex-1 min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <h3 className="text-base font-semibold">{c.candidateName}</h3>
            <span className={`text-xs font-medium px-2 py-0.5 rounded-full ${matchColors[c.matchLevel as keyof typeof matchColors] ?? matchColors['Weak Match']}`}>
              {c.matchLevel}
            </span>
            <span className={`text-xs font-medium px-2 py-0.5 rounded-full ${recColors[c.recommendation] ?? 'bg-gray-400 text-white'}`}>
              {c.recommendation}
            </span>
          </div>
          <p className="text-xs text-gray-500 mt-0.5">
            {c.yearsOfExperience} year{c.yearsOfExperience !== 1 ? 's' : ''} of experience
          </p>
        </div>
        {/* Score */}
        <div className="text-right shrink-0">
          <span className={`text-2xl font-bold ${scoreColor}`}>{c.overallScore}</span>
          <span className="text-xs text-gray-400">/100</span>
        </div>
      </div>

      {/* Score bar */}
      <div className="w-full bg-gray-100 dark:bg-gray-800 rounded-full h-1.5">
        <div
          className={`h-1.5 rounded-full transition-all ${
            c.overallScore >= 75 ? 'bg-green-500' :
            c.overallScore >= 50 ? 'bg-yellow-400' : 'bg-red-400'
          }`}
          style={{ width: `${c.overallScore}%` }}
        />
      </div>

      {/* Experience summary */}
      <p className="text-sm text-gray-600 dark:text-gray-400">{c.experienceSummary}</p>

      {/* Skills */}
      <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {c.matchedSkills.length > 0 && (
          <div className="space-y-1.5">
            <p className="text-xs font-medium text-gray-500 uppercase tracking-wide">Matched Skills</p>
            <div className="flex flex-wrap gap-1.5">
              {c.matchedSkills.map((s) => (
                <span key={s} className="text-xs px-2 py-0.5 rounded-full bg-green-50 dark:bg-green-900/30 text-green-700 dark:text-green-300 border border-green-200 dark:border-green-800">
                  {s}
                </span>
              ))}
            </div>
          </div>
        )}
        {c.missingSkills.length > 0 && (
          <div className="space-y-1.5">
            <p className="text-xs font-medium text-gray-500 uppercase tracking-wide">Missing Skills</p>
            <div className="flex flex-wrap gap-1.5">
              {c.missingSkills.map((s) => (
                <span key={s} className="text-xs px-2 py-0.5 rounded-full bg-red-50 dark:bg-red-900/30 text-red-700 dark:text-red-300 border border-red-200 dark:border-red-800">
                  {s}
                </span>
              ))}
            </div>
          </div>
        )}
      </div>

      {/* Reasoning */}
      <p className="text-xs text-gray-500 border-t border-gray-100 dark:border-gray-800 pt-3">
        <span className="font-medium text-gray-700 dark:text-gray-300">Reasoning: </span>
        {c.reasoning}
      </p>
    </div>
  )
}
