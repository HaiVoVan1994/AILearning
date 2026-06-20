import { useRef, useState } from 'react'
import { uploadDocument } from '@/lib/api'

interface Props {
  onUploaded: () => void
}

export function DocumentUpload({ onUploaded }: Props) {
  const [status, setStatus] = useState<'idle' | 'uploading' | 'error'>('idle')
  const [errorMsg, setErrorMsg] = useState('')
  const [dragging, setDragging] = useState(false)
  const inputRef = useRef<HTMLInputElement>(null)

  async function handleFile(file: File) {
    setStatus('uploading')
    setErrorMsg('')
    try {
      await uploadDocument(file)
      setStatus('idle')
      onUploaded()
    } catch (e) {
      setStatus('error')
      setErrorMsg(e instanceof Error ? e.message : 'Upload failed')
    }
  }

  function onDrop(e: React.DragEvent) {
    e.preventDefault()
    setDragging(false)
    const file = e.dataTransfer.files[0]
    if (file) handleFile(file)
  }

  return (
    <div className="p-4 border-b border-gray-200 dark:border-gray-800">
      <h2 className="text-xs font-semibold text-gray-500 dark:text-gray-400 uppercase tracking-wide mb-3">
        Upload Document
      </h2>

      {status === 'uploading' ? (
        <div className="flex items-center gap-2 text-sm text-gray-500">
          <div className="w-4 h-4 border-2 border-blue-500 border-t-transparent rounded-full animate-spin" />
          Embedding document…
        </div>
      ) : (
        <>
          <div
            onDragOver={(e) => { e.preventDefault(); setDragging(true) }}
            onDragLeave={() => setDragging(false)}
            onDrop={onDrop}
            onClick={() => inputRef.current?.click()}
            className={`border-2 border-dashed rounded-lg p-4 text-center cursor-pointer transition-colors text-sm ${
              dragging
                ? 'border-blue-500 bg-blue-50 dark:bg-blue-950'
                : 'border-gray-300 dark:border-gray-700 hover:border-blue-400 hover:bg-gray-50 dark:hover:bg-gray-900'
            }`}
          >
            <div className="text-2xl mb-1">📄</div>
            <div className="text-gray-500 dark:text-gray-400">
              Drop PDF or TXT here
              <br />
              <span className="text-xs">or click to browse</span>
            </div>
          </div>
          <input
            ref={inputRef}
            type="file"
            accept=".pdf,.txt,.md,.csv"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0]
              if (file) { handleFile(file); e.target.value = '' }
            }}
          />
          {status === 'error' && (
            <p className="mt-2 text-xs text-red-500">{errorMsg}</p>
          )}
        </>
      )}
    </div>
  )
}
