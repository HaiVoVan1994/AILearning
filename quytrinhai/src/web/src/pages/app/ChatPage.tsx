import { type FormEvent, useEffect, useRef, useState } from 'react'
import {
  createConversation,
  getConversationMessages,
  listConversations,
  postChatStream,
  type ConversationResponse,
  type MessageResponse,
} from '@/lib/api'
import { useStream } from '@/hooks/useStream'

interface Message {
  role: 'user' | 'assistant'
  content: string
}

function formatRelativeTime(dateStr: string): string {
  const diff = Date.now() - new Date(dateStr).getTime()
  const mins = Math.floor(diff / 60000)
  if (mins < 1) return 'just now'
  if (mins < 60) return `${mins}m ago`
  const hrs = Math.floor(mins / 60)
  if (hrs < 24) return `${hrs}h ago`
  return `${Math.floor(hrs / 24)}d ago`
}

export default function ChatPage() {
  const [input, setInput] = useState('')
  const [messages, setMessages] = useState<Message[]>([])
  const [conversationId, setConversationId] = useState<string | null>(null)
  const [conversations, setConversations] = useState<ConversationResponse[]>([])
  const [loadingHistory, setLoadingHistory] = useState(false)
  const { content, isStreaming, error, inputTokens, outputTokens, send } = useStream()
  const endRef = useRef<HTMLDivElement>(null)
  const streamingAdded = useRef(false)

  // Load conversation list on mount
  useEffect(() => {
    listConversations()
      .then(setConversations)
      .catch(() => {})
  }, [])

  // When streaming starts, add placeholder assistant message
  useEffect(() => {
    if (isStreaming && !streamingAdded.current) {
      streamingAdded.current = true
      setMessages((prev) => [...prev, { role: 'assistant', content: '' }])
    }
    if (!isStreaming) streamingAdded.current = false
  }, [isStreaming])

  // Update the last assistant message with streaming content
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

  async function handleSelectConversation(conv: ConversationResponse) {
    if (isStreaming) return
    setConversationId(conv.id)
    setLoadingHistory(true)
    try {
      const msgs: MessageResponse[] = await getConversationMessages(conv.id)
      setMessages(msgs.map((m) => ({ role: m.role, content: m.content })))
    } catch {
      setMessages([])
    } finally {
      setLoadingHistory(false)
    }
  }

  function handleNewChat() {
    if (isStreaming) return
    setMessages([])
    setConversationId(null)
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    const msg = input.trim()
    if (!msg || isStreaming) return
    setInput('')
    setMessages((prev) => [...prev, { role: 'user', content: msg }])

    // Lazily create the conversation on the first message
    let activeConvId = conversationId
    if (!activeConvId) {
      try {
        const conv = await createConversation(msg)
        activeConvId = conv.id
        setConversationId(conv.id)
        setConversations((prev) => [conv, ...prev])
      } catch {
        // Continue without persistence if creation fails
      }
    }

    await send((onToken, onDone, onError, signal) =>
      postChatStream(msg, activeConvId, onToken, onDone, onError, signal)
    )

    // Refresh sidebar timestamp for the active conversation
    if (activeConvId) {
      setConversations((prev) =>
        prev.map((c) =>
          c.id === activeConvId ? { ...c, updatedAt: new Date().toISOString() } : c
        )
      )
    }
  }

  return (
    <div className="flex h-full bg-white dark:bg-gray-950">
      {/* Sidebar */}
      <aside className="w-64 shrink-0 border-r border-gray-200 dark:border-gray-800 flex flex-col">
        <div className="p-3 border-b border-gray-200 dark:border-gray-800">
          <button
            onClick={handleNewChat}
            disabled={isStreaming}
            className="w-full text-sm font-medium bg-blue-600 hover:bg-blue-700 disabled:opacity-50 text-white rounded-lg px-3 py-2 transition-colors"
          >
            + New Chat
          </button>
        </div>

        <div className="flex-1 overflow-y-auto py-2">
          {conversations.length === 0 ? (
            <p className="text-xs text-gray-400 text-center mt-8 px-4">No conversations yet</p>
          ) : (
            conversations.map((conv) => (
              <button
                key={conv.id}
                onClick={() => handleSelectConversation(conv)}
                className={`w-full text-left px-3 py-2.5 hover:bg-gray-100 dark:hover:bg-gray-800 transition-colors group ${
                  conversationId === conv.id ? 'bg-gray-100 dark:bg-gray-800' : ''
                }`}
              >
                <p className="text-sm truncate text-gray-800 dark:text-gray-200">{conv.title}</p>
                <p className="text-xs text-gray-400 mt-0.5">{formatRelativeTime(conv.updatedAt)}</p>
              </button>
            ))
          )}
        </div>

      </aside>

      {/* Main chat area */}
      <div className="flex flex-col flex-1 min-w-0">
        {/* Header */}
        <header className="border-b border-gray-200 dark:border-gray-800 px-6 h-14 flex items-center justify-between shrink-0">
          <span className="font-semibold text-sm">QuyTrinhAI Chat</span>
          {(inputTokens > 0 || outputTokens > 0) && (
            <span className="text-xs text-gray-400">
              {inputTokens} in · {outputTokens} out tokens
            </span>
          )}
        </header>

        {/* Messages */}
        <div className="flex-1 overflow-y-auto px-4 py-6 space-y-6 max-w-3xl w-full mx-auto">
          {loadingHistory ? (
            <div className="text-center py-20 text-sm text-gray-400">Loading conversation…</div>
          ) : messages.length === 0 ? (
            <div className="text-center py-20">
              <div className="text-4xl mb-4">🤖</div>
              <h2 className="text-xl font-semibold mb-2">How can I help?</h2>
              <p className="text-gray-400 text-sm">Ask me anything about your enterprise workflows.</p>
            </div>
          ) : null}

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
            <div className="text-center text-sm text-red-500 bg-red-50 dark:bg-red-950 rounded-lg py-3 px-4">
              Error: {error}
            </div>
          )}
          <div ref={endRef} />
        </div>

        {/* Input */}
        <div className="border-t border-gray-200 dark:border-gray-800 px-4 py-4 shrink-0">
          <form onSubmit={handleSubmit} className="max-w-3xl mx-auto flex gap-3 items-end">
            <textarea
              value={input}
              onChange={(e) => setInput(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && !e.shiftKey) {
                  e.preventDefault()
                  handleSubmit(e as unknown as FormEvent)
                }
              }}
              placeholder="Message QuyTrinhAI… (Enter to send, Shift+Enter for newline)"
              rows={1}
              className="flex-1 resize-none rounded-xl border border-gray-200 dark:border-gray-700 bg-white dark:bg-gray-900 px-4 py-3 text-sm focus:outline-none focus:ring-2 focus:ring-blue-500 min-h-[48px] max-h-40 overflow-y-auto"
              style={{ fieldSizing: 'content' } as React.CSSProperties}
              disabled={isStreaming}
            />
            <button
              type="submit"
              disabled={!input.trim() || isStreaming}
              className="bg-blue-600 disabled:bg-gray-300 disabled:cursor-not-allowed text-white rounded-xl px-4 py-3 text-sm font-medium hover:bg-blue-700 transition-colors shrink-0"
            >
              {isStreaming ? '…' : 'Send'}
            </button>
          </form>
        </div>
      </div>
    </div>
  )
}
