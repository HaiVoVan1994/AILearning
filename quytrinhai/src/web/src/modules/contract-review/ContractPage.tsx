import { useState, useRef, useEffect, useCallback, type FormEvent } from 'react'
import {
  uploadContract,
  listContracts,
  listMemories,
  postContractQAStream,
  postContractGraphQAStream,
  postContractMemoryStream,
} from '@/lib/api'
import type { ContractListResponse, MemoryEntryResponse } from '@/lib/api'
import { useStream } from '@/hooks/useStream'
import { cn } from '@/lib/utils'

interface Message {
  role: 'user' | 'assistant'
  content: string
}

function formatBytes(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

function formatDate(iso: string) {
  return new Date(iso).toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' })
}

export default function ContractPage() {
  const [tab, setTab] = useState<'contracts' | 'memory'>('contracts')

  // contracts
  const [contracts, setContracts] = useState<ContractListResponse[]>([])
  const [loadingContracts, setLoadingContracts] = useState(false)
  const [selectedContract, setSelectedContract] = useState<ContractListResponse | null>(null)

  // upload
  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState<string | null>(null)
  const [lastUpload, setLastUpload] = useState<{ fileName: string; count: number; entities: number } | null>(null)
  const [dragging, setDragging] = useState(false)
  const fileInputRef = useRef<HTMLInputElement>(null)

  // memories
  const [memories, setMemories] = useState<MemoryEntryResponse[]>([])
  const [loadingMemories, setLoadingMemories] = useState(false)

  // query mode — standard (RAG + memory) or graph (GraphRAG + RAG + memory)
  const [queryMode, setQueryMode] = useState<'standard' | 'graph'>('standard')

  // chat — follow the same pattern as DocumentChat.tsx
  const [messages, setMessages] = useState<Message[]>([])
  const [input, setInput] = useState('')
  const { content, isStreaming, error, send } = useStream()
  const endRef = useRef<HTMLDivElement>(null)
  const streamingAdded = useRef(false)

  // ── data loading ──────────────────────────────────────────────────────

  const loadContracts = useCallback(async () => {
    setLoadingContracts(true)
    try { setContracts(await listContracts()) }
    catch { /* ignore */ }
    finally { setLoadingContracts(false) }
  }, [])

  const loadMemories = useCallback(async () => {
    setLoadingMemories(true)
    try { setMemories(await listMemories()) }
    catch { /* ignore */ }
    finally { setLoadingMemories(false) }
  }, [])

  useEffect(() => { void loadContracts() }, [loadContracts])
  useEffect(() => { if (tab === 'memory') void loadMemories() }, [tab, loadMemories])

  // Reset conversation and mode when switching contracts
  useEffect(() => { setMessages([]); setInput(''); setQueryMode('standard') }, [selectedContract?.documentId])

  // ── streaming: mirror DocumentChat.tsx pattern ────────────────────────

  useEffect(() => {
    if (isStreaming && !streamingAdded.current) {
      streamingAdded.current = true
      setMessages(prev => [...prev, { role: 'assistant', content: '' }])
    }
    if (!isStreaming) streamingAdded.current = false
  }, [isStreaming])

  useEffect(() => {
    if (!content) return
    setMessages(prev => {
      const updated = [...prev]
      const last = updated[updated.length - 1]
      if (last?.role === 'assistant') updated[updated.length - 1] = { ...last, content }
      return updated
    })
  }, [content])

  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: 'smooth' })
  }, [messages, content])

  // ── upload ────────────────────────────────────────────────────────────

  const handleUpload = useCallback(async (file: File) => {
    setUploading(true)
    setUploadError(null)
    setLastUpload(null)
    try {
      const result = await uploadContract(file)
      setLastUpload({ fileName: result.fileName, count: result.memoriesExtracted, entities: result.entitiesExtracted })
      await loadContracts()
    } catch (err) {
      setUploadError(err instanceof Error ? err.message : 'Upload failed')
    } finally {
      setUploading(false)
    }
  }, [loadContracts])

  const onFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    if (file) void handleUpload(file)
    e.target.value = ''
  }

  const onDrop = (e: React.DragEvent) => {
    e.preventDefault()
    setDragging(false)
    const file = e.dataTransfer.files?.[0]
    if (file) void handleUpload(file)
  }

  // ── chat submit ───────────────────────────────────────────────────────

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault()
    const q = input.trim()
    if (!q || isStreaming) return
    setInput('')
    setMessages(prev => [...prev, { role: 'user', content: q }])

    await send((onToken, onDone, onError, signal) => {
      if (!selectedContract) return postContractMemoryStream(q, onToken, onDone, onError, signal)
      if (queryMode === 'graph') return postContractGraphQAStream(selectedContract.documentId, q, onToken, onDone, onError, signal)
      return postContractQAStream(selectedContract.documentId, q, onToken, onDone, onError, signal)
    })
  }

  // ── render ────────────────────────────────────────────────────────────

  return (
    <div className="h-full flex flex-col bg-neutral-50 dark:bg-neutral-950 text-neutral-900 dark:text-neutral-100">

      <div className="flex-1 overflow-hidden max-w-6xl w-full mx-auto px-6 py-6 flex gap-6 min-h-0">

        {/* ── Left panel ─────────────────────────────────────────────── */}
        <div className="w-80 flex-shrink-0 flex flex-col gap-3">

          {/* Tabs */}
          <div className="flex rounded-xl overflow-hidden border border-neutral-200 dark:border-neutral-700 text-sm font-medium">
            {(['contracts', 'memory'] as const).map(t => (
              <button key={t} onClick={() => setTab(t)}
                className={cn('flex-1 py-2 transition-colors',
                  tab === t
                    ? 'bg-blue-600 text-white'
                    : 'bg-white dark:bg-neutral-900 text-neutral-500 hover:bg-neutral-50 dark:hover:bg-neutral-800')}>
                {t === 'contracts' ? `Contracts (${contracts.length})` : `Memory (${memories.length})`}
              </button>
            ))}
          </div>

          {tab === 'contracts' && (
            <>
              {/* Upload zone */}
              <div
                onDragOver={e => { e.preventDefault(); setDragging(true) }}
                onDragLeave={() => setDragging(false)}
                onDrop={onDrop}
                onClick={() => !uploading && fileInputRef.current?.click()}
                className={cn(
                  'border-2 border-dashed rounded-xl p-5 text-center cursor-pointer transition-colors',
                  dragging ? 'border-blue-400 bg-blue-50 dark:bg-blue-900/20'
                    : 'border-neutral-300 dark:border-neutral-700 hover:border-blue-400 hover:bg-neutral-100 dark:hover:bg-neutral-800/40',
                  uploading && 'opacity-60 pointer-events-none',
                )}
              >
                <input ref={fileInputRef} type="file" accept=".pdf,.txt" className="hidden" onChange={onFileChange} />
                {uploading
                  ? <div className="flex flex-col items-center gap-2 text-sm text-neutral-500">
                      <div className="w-5 h-5 border-2 border-blue-500 border-t-transparent rounded-full animate-spin" />
                      <span>Uploading + extracting memories…</span>
                    </div>
                  : <div className="text-sm text-neutral-400">
                      <div className="text-2xl mb-1">📄</div>
                      <div>Drop contract here</div>
                      <div className="text-xs mt-0.5">PDF or TXT</div>
                    </div>
                }
              </div>

              {lastUpload && (
                <div className="rounded-xl bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800 px-4 py-3 text-sm">
                  <div className="font-medium text-green-800 dark:text-green-300">✓ Uploaded</div>
                  <div className="text-xs text-green-700 dark:text-green-400 mt-0.5 truncate">{lastUpload.fileName}</div>
                  <div className="text-xs text-green-600 dark:text-green-500">{lastUpload.count} memories · {lastUpload.entities} graph entities</div>
                </div>
              )}

              {uploadError && (
                <div className="rounded-xl bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 px-4 py-3 text-sm text-red-700 dark:text-red-400">
                  {uploadError}
                </div>
              )}

              {/* Contract list */}
              <div className="flex-1 overflow-y-auto flex flex-col gap-2 min-h-0">
                {loadingContracts
                  ? <div className="text-sm text-neutral-400 text-center py-6">Loading…</div>
                  : contracts.length === 0
                  ? <div className="text-sm text-neutral-400 text-center py-6">No contracts yet.<br />Upload one above.</div>
                  : contracts.map(c => (
                    <button key={c.documentId}
                      onClick={() => setSelectedContract(prev => prev?.documentId === c.documentId ? null : c)}
                      className={cn(
                        'text-left rounded-xl border px-4 py-3 transition-colors w-full',
                        selectedContract?.documentId === c.documentId
                          ? 'border-blue-400 bg-blue-50 dark:bg-blue-900/20'
                          : 'border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 hover:border-blue-300',
                      )}>
                      <div className="text-sm font-medium truncate">{c.fileName}</div>
                      <div className="text-xs text-neutral-400 mt-1 flex gap-2">
                        <span>{formatBytes(c.fileSizeBytes)}</span>
                        <span>·</span>
                        <span>{c.memoryCount} memories</span>
                        <span>·</span>
                        <span>{formatDate(c.createdAt)}</span>
                      </div>
                    </button>
                  ))
                }
              </div>
            </>
          )}

          {tab === 'memory' && (
            <div className="flex-1 overflow-y-auto flex flex-col gap-2 min-h-0">
              {loadingMemories
                ? <div className="text-sm text-neutral-400 text-center py-6">Loading memories…</div>
                : memories.length === 0
                ? <div className="text-sm text-neutral-400 text-center py-6">No memories yet.<br />Upload a contract first.</div>
                : memories.map(m => (
                  <div key={m.id} className="rounded-xl border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 px-4 py-3">
                    <div className="text-xs text-neutral-800 dark:text-neutral-200 leading-relaxed">{m.content}</div>
                    {m.sourceDocumentName && (
                      <div className="text-xs text-neutral-400 mt-1.5 truncate">{m.sourceDocumentName}</div>
                    )}
                  </div>
                ))
              }
            </div>
          )}
        </div>

        {/* ── Right panel: chat ───────────────────────────────────────── */}
        <div className="flex-1 flex flex-col rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 overflow-hidden min-h-0">

          {/* Header */}
          <div className="border-b border-neutral-200 dark:border-neutral-800 px-6 py-4 flex-shrink-0">
            {selectedContract
              ? <>
                  <div className="font-medium text-sm truncate mb-2">{selectedContract.fileName}</div>
                  {/* Mode toggle — only visible when a contract is selected */}
                  <div className="flex gap-1 rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-700 text-xs font-medium w-fit mb-1.5">
                    <button
                      onClick={() => { setQueryMode('standard'); setMessages([]) }}
                      className={cn('px-3 py-1.5 transition-colors',
                        queryMode === 'standard'
                          ? 'bg-blue-600 text-white'
                          : 'bg-white dark:bg-neutral-900 text-neutral-500 hover:bg-neutral-50 dark:hover:bg-neutral-800')}>
                      RAG + Memory
                    </button>
                    <button
                      onClick={() => { setQueryMode('graph'); setMessages([]) }}
                      className={cn('px-3 py-1.5 transition-colors',
                        queryMode === 'graph'
                          ? 'bg-violet-600 text-white'
                          : 'bg-white dark:bg-neutral-900 text-neutral-500 hover:bg-neutral-50 dark:hover:bg-neutral-800')}>
                      Graph RAG
                    </button>
                  </div>
                  <div className="text-xs text-neutral-400">
                    {queryMode === 'graph'
                      ? 'Entity/relationship graph traversal + RAG + memory'
                      : 'Cosine RAG + semantic memory recall'}
                  </div>
                  <button onClick={() => setSelectedContract(null)} className="text-xs text-blue-500 hover:text-blue-700 mt-1">
                    ← Switch to cross-contract query
                  </button>
                </>
              : <>
                  <div className="text-xs text-neutral-400 uppercase tracking-wide mb-0.5">Cross-contract memory query</div>
                  <div className="font-medium text-sm">Ask across all contracts</div>
                  <div className="text-xs text-neutral-400 mt-0.5">No document selection needed — searches all stored memories</div>
                </>
            }
          </div>

          {/* Messages */}
          <div className="flex-1 overflow-y-auto px-6 py-4 flex flex-col gap-3 min-h-0">
            {messages.length === 0 && !isStreaming && (
              <div className="flex-1 flex flex-col items-center justify-center text-neutral-400 gap-3 py-12">
                <div className="text-4xl">🔍</div>
                {selectedContract
                  ? queryMode === 'graph'
                  ? <div className="text-sm text-center">
                      <div className="font-medium text-violet-600 dark:text-violet-400">Graph RAG mode</div>
                      <div className="text-xs mt-1 text-neutral-500 dark:text-neutral-400">Best for relationship questions</div>
                      <div className="text-xs mt-2 text-neutral-400 space-y-1">
                        <div>"What happens if the vendor misses the SLA?"</div>
                        <div>"What triggers contract termination?"</div>
                        <div>"What are all the penalties in this contract?"</div>
                      </div>
                    </div>
                  : <div className="text-sm text-center">
                      <div className="font-medium text-neutral-600 dark:text-neutral-300">Ask about this contract</div>
                      <div className="text-xs mt-2 text-neutral-400 space-y-1">
                        <div>"What are the payment terms?"</div>
                        <div>"Is there an auto-renewal clause?"</div>
                        <div>"What's the late payment penalty?"</div>
                      </div>
                    </div>
                  : <div className="text-sm text-center">
                      <div className="font-medium text-neutral-600 dark:text-neutral-300">Ask across all your contracts</div>
                      <div className="text-xs mt-2 text-neutral-400 space-y-1">
                        <div>"Compare penalty clauses across all vendor contracts"</div>
                        <div>"Which contracts auto-renew this year?"</div>
                        <div>"What are the payment terms with ABC Corp?"</div>
                      </div>
                    </div>
                }
              </div>
            )}

            {messages.map((m, i) => (
              <div key={i} className={cn('flex gap-3', m.role === 'user' ? 'justify-end' : 'justify-start')}>
                {m.role === 'assistant' && (
                  <div className="w-7 h-7 rounded-full bg-blue-600 flex items-center justify-center text-white text-xs font-bold flex-shrink-0 mt-0.5">AI</div>
                )}
                <div className={cn(
                  'max-w-[80%] rounded-2xl px-4 py-3 text-sm whitespace-pre-wrap leading-relaxed',
                  m.role === 'user'
                    ? 'bg-blue-600 text-white rounded-tr-sm'
                    : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-900 dark:text-neutral-100 rounded-tl-sm',
                )}>
                  {m.content}
                  {m.role === 'assistant' && isStreaming && i === messages.length - 1 && (
                    <span className="inline-block w-1 h-4 bg-blue-500 animate-pulse ml-0.5 align-middle" />
                  )}
                  {m.role === 'assistant' && !m.content && (
                    <span className="flex gap-1 py-0.5">
                      <span className="w-2 h-2 bg-neutral-400 rounded-full animate-bounce [animation-delay:0ms]" />
                      <span className="w-2 h-2 bg-neutral-400 rounded-full animate-bounce [animation-delay:150ms]" />
                      <span className="w-2 h-2 bg-neutral-400 rounded-full animate-bounce [animation-delay:300ms]" />
                    </span>
                  )}
                </div>
                {m.role === 'user' && (
                  <div className="w-7 h-7 rounded-full bg-neutral-200 dark:bg-neutral-700 flex items-center justify-center text-xs font-bold flex-shrink-0 mt-0.5">You</div>
                )}
              </div>
            ))}

            {error && (
              <div className="text-sm text-red-600 bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 rounded-xl px-4 py-3 text-center">
                {error}
              </div>
            )}

            <div ref={endRef} />
          </div>

          {/* Input */}
          <div className="border-t border-neutral-200 dark:border-neutral-800 px-4 py-3 flex-shrink-0">
            <form onSubmit={e => { void handleSubmit(e) }} className="flex gap-3 items-end">
              <textarea
                value={input}
                onChange={e => setInput(e.target.value)}
                onKeyDown={e => {
                  if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void handleSubmit(e as unknown as FormEvent) }
                }}
                placeholder={selectedContract ? `Ask about "${selectedContract.fileName}"…` : 'Ask about all your contracts…'}
                rows={1}
                disabled={isStreaming}
                className="flex-1 resize-none rounded-xl border border-neutral-300 dark:border-neutral-600 bg-neutral-50 dark:bg-neutral-800 px-4 py-2.5 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50 min-h-[44px] max-h-32"
                style={{ fieldSizing: 'content' } as React.CSSProperties}
              />
              <button type="submit" disabled={!input.trim() || isStreaming}
                className="bg-blue-600 hover:bg-blue-700 disabled:opacity-40 disabled:cursor-not-allowed text-white rounded-xl px-4 py-2.5 text-sm font-medium transition-colors flex-shrink-0">
                {isStreaming ? '…' : 'Ask'}
              </button>
            </form>
          </div>
        </div>
      </div>
    </div>
  )
}
