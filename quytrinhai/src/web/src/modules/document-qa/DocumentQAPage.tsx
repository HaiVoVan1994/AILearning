import { useState } from 'react'
import { type DocumentResponse } from '@/lib/api'
import { DocumentUpload } from './DocumentUpload'
import { DocumentList } from './DocumentList'
import { DocumentChat } from './DocumentChat'

export default function DocumentQAPage() {
  const [selectedDoc, setSelectedDoc] = useState<DocumentResponse | null>(null)
  const [refreshKey, setRefreshKey] = useState(0)

  return (
    <div className="flex h-full bg-white dark:bg-gray-950">
      {/* Sidebar */}
      <aside className="w-72 border-r border-gray-200 dark:border-gray-800 flex flex-col shrink-0">
        {/* Sidebar header */}
        <div className="h-14 px-4 flex items-center border-b border-gray-200 dark:border-gray-800 shrink-0">
          <span className="text-sm font-semibold">Document Q&A</span>
        </div>

        <DocumentUpload onUploaded={() => setRefreshKey((k) => k + 1)} />
        <DocumentList
          refreshKey={refreshKey}
          selectedId={selectedDoc?.id ?? null}
          onSelect={setSelectedDoc}
        />
      </aside>

      {/* Main panel */}
      <main className="flex-1 overflow-hidden">
        {selectedDoc ? (
          <DocumentChat document={selectedDoc} />
        ) : (
          <div className="flex flex-col items-center justify-center h-full text-center p-8">
            <div className="text-5xl mb-4">📄</div>
            <h2 className="text-xl font-semibold mb-2">Select a document</h2>
            <p className="text-gray-400 text-sm max-w-xs">
              Upload a PDF or text file, then select it to ask questions about its content.
            </p>
          </div>
        )}
      </main>
    </div>
  )
}
