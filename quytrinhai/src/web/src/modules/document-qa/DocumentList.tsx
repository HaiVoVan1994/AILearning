import { useEffect, useState } from 'react'
import { listDocuments, type DocumentResponse } from '@/lib/api'

interface Props {
  refreshKey: number
  selectedId: string | null
  onSelect: (doc: DocumentResponse) => void
}

function formatBytes(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

export function DocumentList({ refreshKey, selectedId, onSelect }: Props) {
  const [docs, setDocs] = useState<DocumentResponse[]>([])
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    setLoading(true)
    listDocuments()
      .then(setDocs)
      .catch(() => setDocs([]))
      .finally(() => setLoading(false))
  }, [refreshKey])

  if (loading) {
    return (
      <div className="p-4 space-y-2">
        {[0, 1, 2].map((i) => (
          <div key={i} className="h-12 bg-gray-100 dark:bg-gray-800 rounded-lg animate-pulse" />
        ))}
      </div>
    )
  }

  if (docs.length === 0) {
    return (
      <div className="p-4 text-center text-sm text-gray-400">
        No documents yet.
        <br />
        Upload one above to get started.
      </div>
    )
  }

  return (
    <div className="p-2 space-y-1 flex-1 overflow-y-auto">
      {docs.map((doc) => (
        <button
          key={doc.id}
          onClick={() => onSelect(doc)}
          className={`w-full text-left px-3 py-2 rounded-lg text-sm transition-colors ${
            selectedId === doc.id
              ? 'bg-blue-600 text-white'
              : 'hover:bg-gray-100 dark:hover:bg-gray-800 text-gray-700 dark:text-gray-300'
          }`}
        >
          <div className="font-medium truncate">{doc.fileName}</div>
          <div className={`text-xs mt-0.5 ${selectedId === doc.id ? 'text-blue-200' : 'text-gray-400'}`}>
            {formatBytes(doc.fileSizeBytes)}
          </div>
        </button>
      ))}
    </div>
  )
}
