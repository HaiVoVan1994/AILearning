import { useRef, useState } from 'react'
import { extractInvoice } from '@/lib/api'
import type { InvoiceExtractionResult, InvoiceLineItem } from '@/lib/api'

export default function InvoicePage() {
  const [file, setFile] = useState<File | null>(null)
  const [preview, setPreview] = useState<string | null>(null)
  const [result, setResult] = useState<InvoiceExtractionResult | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const inputRef = useRef<HTMLInputElement>(null)

  const handleFileChange = (selected: File | null) => {
    if (!selected) return
    if (preview) URL.revokeObjectURL(preview)
    setFile(selected)
    setPreview(URL.createObjectURL(selected))
    setResult(null)
    setError(null)
  }

  const handleExtract = async () => {
    if (!file) return
    setLoading(true)
    setError(null)
    setResult(null)
    try {
      const data = await extractInvoice(file)
      setResult(data)
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Extraction failed')
    } finally {
      setLoading(false)
    }
  }

  const handleDrop = (e: React.DragEvent) => {
    e.preventDefault()
    const dropped = e.dataTransfer.files[0]
    if (dropped?.type.startsWith('image/')) handleFileChange(dropped)
  }

  return (
    <div className="min-h-full bg-gray-50 dark:bg-gray-950 text-gray-900 dark:text-gray-100">
      <div className="max-w-4xl mx-auto px-6 py-10 space-y-8">
        <div>
          <h1 className="text-2xl font-bold">Invoice Extraction</h1>
          <p className="text-sm text-gray-500 mt-1">
            Upload an invoice image — AI reads it and extracts vendor, line items, and totals.
          </p>
        </div>

        {/* Upload area */}
        <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6 space-y-4">
          <div
            onClick={() => inputRef.current?.click()}
            onDrop={handleDrop}
            onDragOver={(e) => e.preventDefault()}
            className="border-2 border-dashed border-gray-300 dark:border-gray-700 rounded-lg p-8 text-center cursor-pointer hover:border-blue-400 dark:hover:border-blue-500 transition-colors"
          >
            {preview ? (
              <img
                src={preview}
                alt="Invoice preview"
                className="max-h-64 mx-auto rounded object-contain"
              />
            ) : (
              <div className="space-y-2">
                <div className="text-3xl">🧾</div>
                <p className="text-sm font-medium">Click to upload or drag and drop</p>
                <p className="text-xs text-gray-400">JPEG, PNG, WEBP</p>
              </div>
            )}
          </div>
          <input
            ref={inputRef}
            type="file"
            accept="image/*"
            className="hidden"
            onChange={(e) => handleFileChange(e.target.files?.[0] ?? null)}
          />
          {file && (
            <p className="text-xs text-gray-500 truncate">
              {file.name} — {(file.size / 1024).toFixed(0)} KB
            </p>
          )}
          <button
            onClick={handleExtract}
            disabled={!file || loading}
            className="w-full py-2.5 rounded-lg bg-blue-600 hover:bg-blue-700 disabled:opacity-50 disabled:cursor-not-allowed text-white font-medium text-sm transition-colors"
          >
            {loading ? 'Step 1: reading image · Step 2: structuring data… (~60–90 s)' : 'Extract Invoice Data'}
          </button>
        </div>

        {/* Loading */}
        {loading && (
          <div className="flex items-center gap-3 text-sm text-gray-500">
            <svg className="animate-spin h-4 w-4 text-blue-500" fill="none" viewBox="0 0 24 24">
              <circle className="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" strokeWidth="4" />
              <path className="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8v8z" />
            </svg>
            llava is reading the image, then llama3.1 structures the data — two AI calls…
          </div>
        )}

        {/* Error */}
        {error && (
          <div className="bg-red-50 dark:bg-red-950/40 border border-red-200 dark:border-red-800 rounded-xl p-4 text-sm text-red-700 dark:text-red-300">
            <strong>Error:</strong> {error}
          </div>
        )}

        {/* Result */}
        {result && <ResultPanel result={result} />}
      </div>
    </div>
  )
}

function ResultPanel({ result }: { result: InvoiceExtractionResult }) {
  const fmt = (n: number) =>
    n === 0 ? '—' : n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })

  return (
    <div className="space-y-6">
      {/* Header card */}
      <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-6">
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 text-sm">
          <Field label="Vendor" value={result.vendor || '—'} />
          <Field label="Invoice #" value={result.invoiceNumber || '—'} />
          <Field label="Invoice Date" value={result.invoiceDate || '—'} />
          <Field label="Due Date" value={result.dueDate || '—'} />
        </div>
      </div>

      {/* Line items */}
      <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 overflow-hidden">
        <div className="px-6 py-4 border-b border-gray-100 dark:border-gray-800">
          <h3 className="font-semibold text-sm">Line Items</h3>
        </div>
        {result.lineItems.length === 0 ? (
          <p className="px-6 py-4 text-sm text-gray-400">No line items extracted.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="bg-gray-50 dark:bg-gray-800/50 text-gray-500 text-xs uppercase tracking-wide">
                  <th className="px-6 py-3 text-left">Description</th>
                  <th className="px-6 py-3 text-right">Qty</th>
                  <th className="px-6 py-3 text-right">Unit Price</th>
                  <th className="px-6 py-3 text-right">Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-gray-100 dark:divide-gray-800">
                {result.lineItems.map((item, i) => (
                  <LineItemRow key={i} item={item} currency={result.currency} fmt={fmt} />
                ))}
              </tbody>
            </table>
          </div>
        )}

        {/* Totals footer */}
        <div className="border-t border-gray-100 dark:border-gray-800 px-6 py-4 space-y-1 text-sm">
          <TotalRow label="Subtotal" value={`${fmt(result.subtotal)} ${result.currency}`} />
          <TotalRow label="Tax" value={`${fmt(result.taxAmount)} ${result.currency}`} />
          <TotalRow
            label="Total"
            value={`${fmt(result.totalAmount)} ${result.currency}`}
            bold
          />
        </div>
      </div>
    </div>
  )
}

function Field({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="text-xs text-gray-400 mb-0.5">{label}</p>
      <p className="font-medium truncate">{value}</p>
    </div>
  )
}

function LineItemRow({
  item,
  currency,
  fmt,
}: {
  item: InvoiceLineItem
  currency: string
  fmt: (n: number) => string
}) {
  return (
    <tr className="hover:bg-gray-50 dark:hover:bg-gray-800/30 transition-colors">
      <td className="px-6 py-3 font-medium">{item.description || '—'}</td>
      <td className="px-6 py-3 text-right text-gray-500">{item.quantity}</td>
      <td className="px-6 py-3 text-right text-gray-500">{fmt(item.unitPrice)} {currency}</td>
      <td className="px-6 py-3 text-right font-medium">{fmt(item.total)} {currency}</td>
    </tr>
  )
}

function TotalRow({ label, value, bold }: { label: string; value: string; bold?: boolean }) {
  return (
    <div className={`flex justify-between ${bold ? 'font-bold text-base border-t border-gray-200 dark:border-gray-700 pt-1 mt-1' : 'text-gray-500'}`}>
      <span>{label}</span>
      <span>{value}</span>
    </div>
  )
}
