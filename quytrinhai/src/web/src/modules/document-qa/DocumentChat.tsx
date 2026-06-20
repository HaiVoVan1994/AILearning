import { type FormEvent, useEffect, useRef, useState } from 'react'
import { postDocumentQAStream, type DocumentResponse } from '@/lib/api'
import { useStream } from '@/hooks/useStream'

interface Message {
  role: 'user' | 'assistant'
  content: string
}

interface Props {
  document: DocumentResponse
}

export function DocumentChat({ document }: Props) {
  const [input, setInput] = useState('')
  const [messages, setMessages] = useState<Message[]>([])
  const { content, isStreaming, error, inputTokens, outputTokens, send } = useStream()
  const endRef = useRef<HTMLDivElement>(null)
  const streamingAdded = useRef(false)

  // Reset conversation when switching documents
  useEffect(() => {
    setMessages([])
    setInput('')
  }, [document.id])

  useEffect(() => {
    if (isStreaming && !streamingAdded.current) {
      streamingAdded.current = true
      setMessages((prev) => [...prev, { role: 'assistant', content: '' }])
    }
    if (!isStreaming) streamingAdded.current = false
  }, [isStreaming])

  useEffect(() => {
    if (!content) return
    setMessages((prev) => {
      const updated = [...prev]
      const last = updated[updated.length - 1]
      if (last?.role === 'assistant') updated[updated.length - 1] = { ...last, content }
      return updated
    })
  }, [content])

  useEffect(() => {
    endRef.current?.scrollIntoView({ behavior: 'smooth' })
  }, [messages, content])

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    const q = input.trim()
    if (!q || isStreaming) return
    setInput('')
    setMessages((prev) => [...prev, { role: 'user', content: q }])
    await send((onToken, onDone, onError, signal) =>
      postDocumentQAStream(document.id, q, onToken, onDone, onError, signal)
    )
  }

  return (
    <div className="flex flex-col h-full">
      {/* Document header */}
      <div className="border-b border-gray-200 dark:border-gray-800 px-6 py-3 flex items-center justify-between shrink-0">
        <div>
          <p className="text-xs text-gray-400 uppercase tracking-wide">Asking about</p>
          <p className="text-sm font-medium truncate max-w-xs">{document.fileName}</p>
        </div>
        {(inputTokens > 0 || outputTokens > 0) && (
          <span className="text-xs text-gray-400">{inputTokens} in · {outputTokens} out</span>
        )}
      </div>

      {/* Messages */}
      <div className="flex-1 overflow-y-auto px-6 py-6 space-y-6">
        {messages.length === 0 && (
          <div className="text-center py-16">
            <div className="text-4xl mb-3">💬</div>
            <h3 className="font-semibold mb-1">Ask a question</h3>
            <p className="text-sm text-gray-400">
              I'll search the document and answer based on what's in it.
            </p>
          </div>
        )}

        {messages.map((m, i) => (
          <div key={i} className={`flex gap-3 ${m.role === 'user' ? 'justify-end' : 'justify-start'}`}>
            {m.role === 'assistant' && (
              <div className="w-8 h-8 rounded-full bg-blue-600 flex items-center justify-center text-white text-xs font-bold shrink-0 mt-0.5">
                AI
              </div>
            )}
            <div
              className={`max-w-xl rounded-2xl px-4 py-3 text-sm whitespace-pre-wrap ${
                m.role === 'user'
                  ? 'bg-blue-600 text-white rounded-tr-sm'
                  : 'bg-gray-100 dark:bg-gray-800 text-gray-900 dark:text-gray-100 rounded-tl-sm'
              }`}
            >
              {m.content}
              {m.role === 'assistant' && isStreaming && i === messages.length - 1 && (
                <span className="inline-block w-1 h-4 bg-blue-500 animate-pulse ml-0.5 align-middle" />
              )}
              {m.role === 'assistant' && !m.content && (
                <span className="flex gap-1 py-1">
                  <span className="w-2 h-2 bg-gray-400 rounded-full animate-bounce [animation-delay:0ms]" />
                  <span className="w-2 h-2 bg-gray-400 rounded-full animate-bounce [animation-delay:150ms]" />
                  <span className="w-2 h-2 bg-gray-400 rounded-full animate-bounce [animation-delay:300ms]" />
                </span>
              )}
            </div>
            {m.role === 'user' && (
              <div className="w-8 h-8 rounded-full bg-gray-200 dark:bg-gray-700 flex items-center justify-center text-xs font-bold shrink-0 mt-0.5">
                You
              </div>
            )}
          </div>
        ))}

        {error && (
          <div className="text-sm text-red-500 bg-red-50 dark:bg-red-950 rounded-lg py-3 px-4 text-center">
            {error}
          </div>
        )}
        <div ref={endRef} />
      </div>

      {/* Input */}
      <div className="border-t border-gray-200 dark:border-gray-800 px-6 py-4 shrink-0">
        <form onSubmit={handleSubmit} className="flex gap-3 items-end">
          <textarea
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault()
                handleSubmit(e as unknown as FormEvent)
              }
            }}
            placeholder="Ask a question about this document…"
            rows={1}
            disabled={isStreaming}
            className="flex-1 resize-none rounded-xl border border-gray-200 dark:border-gray-700 bg-white dark:bg-gray-900 px-4 py-3 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500 min-h-[48px] max-h-40"
            style={{ fieldSizing: 'content' } as React.CSSProperties}
          />
          <button
            type="submit"
            disabled={!input.trim() || isStreaming}
            className="bg-blue-600 disabled:bg-gray-300 disabled:cursor-not-allowed text-white rounded-xl px-4 py-3 text-sm font-medium hover:bg-blue-700 transition-colors shrink-0"
          >
            {isStreaming ? '…' : 'Ask'}
          </button>
        </form>
      </div>
    </div>
  )
}
