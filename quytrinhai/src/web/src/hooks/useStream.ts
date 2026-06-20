import { useCallback, useRef, useState } from 'react'

export interface StreamState {
  content: string
  isStreaming: boolean
  error: string | null
  inputTokens: number
  outputTokens: number
}

export interface UsageInfo {
  inputTokens: number
  outputTokens: number
  model: string
}

export type StreamerFn = (
  onToken: (text: string) => void,
  onDone: (usage: UsageInfo) => void,
  onError: (msg: string) => void,
  signal: AbortSignal,
) => Promise<void>

export function useStream() {
  const [state, setState] = useState<StreamState>({
    content: '',
    isStreaming: false,
    error: null,
    inputTokens: 0,
    outputTokens: 0,
  })

  const abortRef = useRef<AbortController | null>(null)

  const send = useCallback(async (streamer: StreamerFn) => {
    abortRef.current?.abort()
    const ctrl = new AbortController()
    abortRef.current = ctrl

    setState({ content: '', isStreaming: true, error: null, inputTokens: 0, outputTokens: 0 })

    await streamer(
      (text) => setState((s) => ({ ...s, content: s.content + text })),
      (usage) => setState((s) => ({ ...s, isStreaming: false, inputTokens: usage.inputTokens, outputTokens: usage.outputTokens })),
      (msg) => setState((s) => ({ ...s, isStreaming: false, error: msg })),
      ctrl.signal,
    )
  }, [])

  const cancel = useCallback(() => {
    abortRef.current?.abort()
    setState((s) => ({ ...s, isStreaming: false }))
  }, [])

  return { ...state, send, cancel }
}
