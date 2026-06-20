import { useEffect, useRef, useState } from 'react'
import {
  listProcurementInvoices, uploadProcurementInvoice,
  linkInvoiceVendor, approveInvoice, disputeInvoice,
  listVendors,
} from '@/lib/api'
import type { ProcurementInvoice, VendorSummary, PurchaseOrderResponse } from '@/lib/api'
import { getVendor } from '@/lib/api'

const STATUS_COLORS: Record<string, string> = {
  pending_match: 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400',
  mismatch: 'bg-red-100 text-red-800 dark:bg-red-900/30 dark:text-red-400',
  matched: 'bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-400',
  approved: 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400',
  disputed: 'bg-orange-100 text-orange-800 dark:bg-orange-900/30 dark:text-orange-400',
}

function InvoiceCard({
  invoice,
  vendors,
  onUpdate,
}: {
  invoice: ProcurementInvoice
  vendors: VendorSummary[]
  onUpdate: (updated: ProcurementInvoice) => void
}) {
  const [expanded, setExpanded] = useState(false)
  const [selectedVendorId, setSelectedVendorId] = useState(invoice.vendorId ?? '')
  const [vendorPos, setVendorPos] = useState<PurchaseOrderResponse[]>([])
  const [selectedPoId, setSelectedPoId] = useState(invoice.purchaseOrderId ?? '')
  const [loading, setLoading] = useState(false)
  const [disputeReason, setDisputeReason] = useState('')
  const [showDispute, setShowDispute] = useState(false)

  async function handleVendorChange(vendorId: string) {
    setSelectedVendorId(vendorId)
    setSelectedPoId('')
    if (vendorId) {
      const detail = await getVendor(vendorId)
      setVendorPos(detail.purchaseOrders)
    } else {
      setVendorPos([])
    }
  }

  async function handleLink() {
    if (!selectedVendorId) return
    setLoading(true)
    try {
      const updated = await linkInvoiceVendor(invoice.id, selectedVendorId, selectedPoId || undefined)
      onUpdate(updated)
    } finally {
      setLoading(false)
    }
  }

  async function handleApprove() {
    setLoading(true)
    try {
      const updated = await approveInvoice(invoice.id)
      onUpdate(updated)
    } finally {
      setLoading(false)
    }
  }

  async function handleDispute() {
    if (!disputeReason.trim()) return
    setLoading(true)
    try {
      const updated = await disputeInvoice(invoice.id, disputeReason)
      onUpdate(updated)
      setShowDispute(false)
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800">
      <button
        onClick={() => setExpanded(s => !s)}
        className="w-full flex items-center justify-between p-4 text-left"
      >
        <div className="flex items-center gap-3">
          <div>
            <p className="text-sm font-medium text-gray-900 dark:text-gray-100">
              {invoice.vendorName ?? (invoice.vendorNameExtracted || invoice.fileName)}
            </p>
            <p className="text-xs text-gray-400 mt-0.5">
              {invoice.invoiceNumber ? `#${invoice.invoiceNumber}` : 'No invoice number'}
              {invoice.invoiceDate ? ` · ${new Date(invoice.invoiceDate).toLocaleDateString()}` : ''}
            </p>
          </div>
        </div>
        <div className="flex items-center gap-3">
          <p className="text-sm font-medium text-gray-900 dark:text-gray-100">
            {invoice.currency} {invoice.totalAmount.toLocaleString()}
          </p>
          <span className={`text-xs px-2 py-0.5 rounded font-medium ${STATUS_COLORS[invoice.status] ?? ''}`}>
            {invoice.status.replace('_', ' ')}
          </span>
          <span className="text-gray-400 text-xs">{expanded ? '▲' : '▼'}</span>
        </div>
      </button>

      {expanded && (
        <div className="px-4 pb-4 space-y-4 border-t border-gray-100 dark:border-gray-800 pt-4">
          {/* Line items */}
          {invoice.lineItems.length > 0 && (
            <table className="w-full text-xs">
              <thead>
                <tr className="text-gray-400 border-b border-gray-100 dark:border-gray-800">
                  <th className="text-left pb-1 font-medium">Description</th>
                  <th className="text-right pb-1 font-medium">Qty</th>
                  <th className="text-right pb-1 font-medium">Unit Price</th>
                  <th className="text-right pb-1 font-medium">Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-gray-50 dark:divide-gray-800">
                {invoice.lineItems.map((li, i) => (
                  <tr key={i}>
                    <td className="py-1 text-gray-700 dark:text-gray-300">{li.description}</td>
                    <td className="py-1 text-right text-gray-500">{li.quantity}</td>
                    <td className="py-1 text-right text-gray-500">{li.unitPrice.toLocaleString()}</td>
                    <td className="py-1 text-right text-gray-700 dark:text-gray-300">{li.total.toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot className="border-t border-gray-100 dark:border-gray-800">
                <tr>
                  <td colSpan={3} className="pt-1 text-right text-gray-500 font-medium">Tax</td>
                  <td className="pt-1 text-right text-gray-500">{invoice.taxAmount.toLocaleString()}</td>
                </tr>
                <tr>
                  <td colSpan={3} className="text-right text-gray-900 dark:text-gray-100 font-semibold">Total</td>
                  <td className="text-right text-gray-900 dark:text-gray-100 font-semibold">{invoice.totalAmount.toLocaleString()}</td>
                </tr>
              </tfoot>
            </table>
          )}

          {/* Match notes */}
          {invoice.matchNotes && (
            <div className="bg-gray-50 dark:bg-gray-800/50 rounded-lg p-3">
              <p className="text-xs text-gray-600 dark:text-gray-400 whitespace-pre-line">{invoice.matchNotes}</p>
            </div>
          )}

          {/* Actions */}
          {invoice.status === 'pending_match' && (
            <div className="space-y-2">
              <p className="text-xs font-medium text-gray-700 dark:text-gray-300">Link to vendor & run 3-way match</p>
              <div className="flex gap-2">
                <select
                  value={selectedVendorId}
                  onChange={e => handleVendorChange(e.target.value)}
                  className="flex-1 px-3 py-2 text-xs border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                >
                  <option value="">Select vendor…</option>
                  {vendors.map(v => <option key={v.id} value={v.id}>{v.name}</option>)}
                </select>
                {vendorPos.length > 0 && (
                  <select
                    value={selectedPoId}
                    onChange={e => setSelectedPoId(e.target.value)}
                    className="flex-1 px-3 py-2 text-xs border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                  >
                    <option value="">No PO (skip match)</option>
                    {vendorPos.map(po => (
                      <option key={po.id} value={po.id}>{po.poNumber} — {po.currency} {po.totalAmount.toLocaleString()}</option>
                    ))}
                  </select>
                )}
                <button
                  onClick={handleLink} disabled={!selectedVendorId || loading}
                  className="px-3 py-2 text-xs font-medium text-white bg-blue-600 hover:bg-blue-700 disabled:opacity-50 rounded-lg transition-colors"
                >
                  {loading ? '…' : 'Match'}
                </button>
              </div>
            </div>
          )}

          {(invoice.status === 'matched' || invoice.status === 'mismatch') && (
            <div className="flex gap-2">
              <button
                onClick={handleApprove} disabled={loading}
                className="px-3 py-1.5 text-xs font-medium text-white bg-green-600 hover:bg-green-700 disabled:opacity-50 rounded-lg transition-colors"
              >
                Approve Payment
              </button>
              <button
                onClick={() => setShowDispute(s => !s)}
                className="px-3 py-1.5 text-xs font-medium text-red-600 dark:text-red-400 border border-red-200 dark:border-red-800 hover:bg-red-50 dark:hover:bg-red-950/30 rounded-lg transition-colors"
              >
                Raise Dispute
              </button>
            </div>
          )}

          {showDispute && (
            <div className="flex gap-2">
              <input
                value={disputeReason} onChange={e => setDisputeReason(e.target.value)}
                placeholder="Describe the discrepancy…"
                className="flex-1 px-3 py-2 text-xs border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-red-500"
              />
              <button
                onClick={handleDispute} disabled={loading || !disputeReason.trim()}
                className="px-3 py-2 text-xs font-medium text-white bg-red-600 hover:bg-red-700 disabled:opacity-50 rounded-lg transition-colors"
              >
                {loading ? '…' : 'Submit'}
              </button>
            </div>
          )}
        </div>
      )}
    </div>
  )
}

export default function InvoicesPage() {
  const [invoices, setInvoices] = useState<ProcurementInvoice[]>([])
  const [vendors, setVendors] = useState<VendorSummary[]>([])
  const [loading, setLoading] = useState(true)
  const [uploading, setUploading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const fileRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    Promise.all([listProcurementInvoices(), listVendors()])
      .then(([invs, vends]) => { setInvoices(invs); setVendors(vends) })
      .catch((e: Error) => setError(e.message))
      .finally(() => setLoading(false))
  }, [])

  async function handleUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0]
    if (!file) return
    setUploading(true)
    setError(null)
    try {
      const invoice = await uploadProcurementInvoice(file)
      setInvoices(prev => [invoice, ...prev])
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setUploading(false)
      if (fileRef.current) fileRef.current.value = ''
    }
  }

  function updateInvoice(updated: ProcurementInvoice) {
    setInvoices(prev => prev.map(i => i.id === updated.id ? updated : i))
  }

  const pending = invoices.filter(i => i.status === 'pending_match' || i.status === 'mismatch')
  const rest = invoices.filter(i => i.status !== 'pending_match' && i.status !== 'mismatch')

  return (
    <div className="p-8 max-w-4xl mx-auto space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">Invoices</h1>
          <p className="mt-1 text-sm text-gray-500 dark:text-gray-400">Upload vendor invoices — AI extracts and matches automatically</p>
        </div>
        <div>
          <input ref={fileRef} type="file" accept="image/*" className="hidden" onChange={handleUpload} />
          <button
            onClick={() => fileRef.current?.click()}
            disabled={uploading}
            className="px-4 py-2 text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 disabled:opacity-50 rounded-lg transition-colors"
          >
            {uploading ? 'Extracting…' : 'Upload Invoice'}
          </button>
        </div>
      </div>

      {error && <p className="text-sm text-red-500">{error}</p>}

      {loading ? (
        <p className="text-sm text-gray-400">Loading…</p>
      ) : invoices.length === 0 ? (
        <div className="text-center py-16 text-gray-400">
          <p className="text-sm">No invoices yet.</p>
          <p className="text-xs mt-1">Upload a vendor invoice image to get started.</p>
        </div>
      ) : (
        <div className="space-y-6">
          {pending.length > 0 && (
            <div className="space-y-2">
              <h2 className="text-xs font-semibold uppercase tracking-wide text-gray-400">Needs Action ({pending.length})</h2>
              {pending.map(inv => (
                <InvoiceCard key={inv.id} invoice={inv} vendors={vendors} onUpdate={updateInvoice} />
              ))}
            </div>
          )}
          {rest.length > 0 && (
            <div className="space-y-2">
              <h2 className="text-xs font-semibold uppercase tracking-wide text-gray-400">All Invoices ({rest.length})</h2>
              {rest.map(inv => (
                <InvoiceCard key={inv.id} invoice={inv} vendors={vendors} onUpdate={updateInvoice} />
              ))}
            </div>
          )}
        </div>
      )}
    </div>
  )
}
