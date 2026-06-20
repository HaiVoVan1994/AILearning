import { useEffect, useState } from 'react'
import { useParams, Link } from 'react-router-dom'
import { getVendor, createPurchaseOrder } from '@/lib/api'
import type { VendorDetail, PurchaseOrderResponse, ProcurementInvoice } from '@/lib/api'
import VendorRiskPanel from '@/modules/vendor-risk/VendorRiskPanel'

const STATUS_COLORS: Record<string, string> = {
  pending_match: 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400',
  mismatch: 'bg-red-100 text-red-800 dark:bg-red-900/30 dark:text-red-400',
  matched: 'bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-400',
  approved: 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400',
  disputed: 'bg-orange-100 text-orange-800 dark:bg-orange-900/30 dark:text-orange-400',
  issued: 'bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-400',
  received: 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400',
  closed: 'bg-gray-100 text-gray-600 dark:bg-gray-800 dark:text-gray-400',
}

type Tab = 'overview' | 'invoices' | 'contracts' | 'risk'

export default function VendorProfilePage() {
  const { id } = useParams<{ id: string }>()
  const [vendor, setVendor] = useState<VendorDetail | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [activeTab, setActiveTab] = useState<Tab>('overview')

  // PO form
  const [showPoForm, setShowPoForm] = useState(false)
  const [poNumber, setPoNumber] = useState('')
  const [poDesc, setPoDesc] = useState('')
  const [poAmount, setPoAmount] = useState('')
  const [poCurrency, setPoCurrency] = useState('USD')
  const [poIssuedAt, setPoIssuedAt] = useState('')
  const [poSaving, setPoSaving] = useState(false)
  const [poError, setPoError] = useState<string | null>(null)

  useEffect(() => {
    if (!id) return
    getVendor(id)
      .then(setVendor)
      .catch((e: Error) => setError(e.message))
      .finally(() => setLoading(false))
  }, [id])

  async function handleCreatePo(e: React.FormEvent) {
    e.preventDefault()
    if (!id) return
    setPoError(null)
    setPoSaving(true)
    try {
      const po = await createPurchaseOrder(id, {
        poNumber, description: poDesc,
        totalAmount: parseFloat(poAmount), currency: poCurrency,
        issuedAt: poIssuedAt || undefined,
      })
      setVendor(prev => prev ? { ...prev, purchaseOrders: [po, ...prev.purchaseOrders] } : prev)
      setPoNumber(''); setPoDesc(''); setPoAmount(''); setPoIssuedAt('')
      setShowPoForm(false)
    } catch (err) {
      setPoError((err as Error).message)
    } finally {
      setPoSaving(false)
    }
  }

  if (loading) return <div className="p-8 text-sm text-gray-400">Loading…</div>
  if (error) return <div className="p-8 text-sm text-red-500">{error}</div>
  if (!vendor) return <div className="p-8 text-sm text-gray-400">Vendor not found.</div>

  const totalSpend = vendor.invoices
    .filter(i => i.status === 'approved')
    .reduce((sum, i) => sum + i.totalAmount, 0)

  return (
    <div className="p-8 max-w-5xl mx-auto space-y-6">
      {/* Header */}
      <div className="flex items-start justify-between">
        <div className="flex items-center gap-4">
          <div className="w-12 h-12 rounded-xl bg-gray-100 dark:bg-gray-800 flex items-center justify-center text-lg font-semibold text-gray-600 dark:text-gray-300">
            {vendor.name[0].toUpperCase()}
          </div>
          <div>
            <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">{vendor.name}</h1>
            <p className="text-sm text-gray-500 capitalize">
              {vendor.category}
              {vendor.email ? ` · ${vendor.email}` : ''}
              {vendor.phone ? ` · ${vendor.phone}` : ''}
            </p>
          </div>
        </div>
        <span className={`text-xs px-2.5 py-1 rounded-full font-medium ${
          vendor.status === 'active' ? 'bg-green-100 text-green-700 dark:bg-green-900/30 dark:text-green-400' :
          vendor.status === 'blacklisted' ? 'bg-red-100 text-red-700 dark:bg-red-900/30 dark:text-red-400' :
          'bg-gray-100 text-gray-500'
        }`}>
          {vendor.status}
        </span>
      </div>

      {/* Quick stats */}
      <div className="grid grid-cols-4 gap-4">
        {[
          { label: 'Purchase Orders', value: vendor.purchaseOrders.length },
          { label: 'Invoices', value: vendor.invoices.length },
          { label: 'Contracts', value: vendor.contracts.length },
          { label: 'Total Approved Spend', value: `$${totalSpend.toLocaleString()}` },
        ].map(s => (
          <div key={s.label} className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-4 text-center">
            <p className="text-2xl font-semibold text-gray-900 dark:text-gray-100">{s.value}</p>
            <p className="text-xs text-gray-400 mt-0.5">{s.label}</p>
          </div>
        ))}
      </div>

      {/* Tabs */}
      <div className="border-b border-gray-200 dark:border-gray-800">
        <div className="flex gap-0">
          {(['overview', 'invoices', 'contracts', 'risk'] as Tab[]).map(tab => (
            <button
              key={tab}
              onClick={() => setActiveTab(tab)}
              className={`px-4 py-2.5 text-sm font-medium capitalize border-b-2 transition-colors ${
                activeTab === tab
                  ? 'border-blue-600 text-blue-600 dark:text-blue-400 dark:border-blue-400'
                  : 'border-transparent text-gray-500 hover:text-gray-700 dark:hover:text-gray-300'
              }`}
            >
              {tab === 'overview' ? `overview (${vendor.purchaseOrders.length} POs)`
                : tab === 'invoices' ? `invoices (${vendor.invoices.length})`
                : tab === 'contracts' ? `contracts (${vendor.contracts.length})`
                : 'risk check'}
            </button>
          ))}
        </div>
      </div>

      {/* Tab content */}
      {activeTab === 'overview' && (
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100">Purchase Orders</h2>
            <button
              onClick={() => setShowPoForm(s => !s)}
              className="text-xs px-3 py-1.5 bg-blue-600 hover:bg-blue-700 text-white rounded-lg transition-colors"
            >
              {showPoForm ? 'Cancel' : '+ New PO'}
            </button>
          </div>

          {showPoForm && (
            <form onSubmit={handleCreatePo} className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-4 space-y-3">
              {poError && <p className="text-xs text-red-500">{poError}</p>}
              <div className="grid grid-cols-2 gap-3">
                <div className="space-y-1">
                  <label className="text-xs font-medium text-gray-700 dark:text-gray-300">PO Number *</label>
                  <input required value={poNumber} onChange={e => setPoNumber(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                    placeholder="PO-2026-001" />
                </div>
                <div className="space-y-1">
                  <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Issued Date</label>
                  <input type="date" value={poIssuedAt} onChange={e => setPoIssuedAt(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500" />
                </div>
                <div className="col-span-2 space-y-1">
                  <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Description *</label>
                  <input required value={poDesc} onChange={e => setPoDesc(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                    placeholder="Software development services Q1 2026" />
                </div>
                <div className="space-y-1">
                  <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Total Amount *</label>
                  <input required type="number" min="0" step="0.01" value={poAmount} onChange={e => setPoAmount(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                    placeholder="5000.00" />
                </div>
                <div className="space-y-1">
                  <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Currency</label>
                  <select value={poCurrency} onChange={e => setPoCurrency(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500">
                    <option>USD</option><option>VND</option><option>EUR</option><option>SGD</option>
                  </select>
                </div>
              </div>
              <button type="submit" disabled={poSaving}
                className="px-4 py-2 text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 disabled:opacity-50 rounded-lg transition-colors">
                {poSaving ? 'Saving…' : 'Create PO'}
              </button>
            </form>
          )}

          {vendor.purchaseOrders.length === 0 ? (
            <p className="text-sm text-gray-400">No purchase orders yet.</p>
          ) : (
            <div className="space-y-2">
              {vendor.purchaseOrders.map((po: PurchaseOrderResponse) => (
                <div key={po.id} className="flex items-center justify-between p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800">
                  <div>
                    <p className="text-sm font-medium text-gray-900 dark:text-gray-100">{po.poNumber}</p>
                    <p className="text-xs text-gray-500 mt-0.5">{po.description}</p>
                    {po.issuedAt && <p className="text-xs text-gray-400">{new Date(po.issuedAt).toLocaleDateString()}</p>}
                  </div>
                  <div className="text-right">
                    <p className="text-sm font-medium text-gray-900 dark:text-gray-100">
                      {po.currency} {po.totalAmount.toLocaleString()}
                    </p>
                    <span className={`text-xs px-1.5 py-0.5 rounded font-medium ${STATUS_COLORS[po.status] ?? ''}`}>
                      {po.status}
                    </span>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {activeTab === 'invoices' && (
        <div className="space-y-2">
          {vendor.invoices.length === 0 ? (
            <p className="text-sm text-gray-400">No invoices linked. <Link to="/app/invoices" className="text-blue-600 dark:text-blue-400 hover:underline">Upload an invoice →</Link></p>
          ) : vendor.invoices.map((inv: ProcurementInvoice) => (
            <div key={inv.id} className="p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800">
              <div className="flex items-start justify-between">
                <div>
                  <p className="text-sm font-medium text-gray-900 dark:text-gray-100">
                    {inv.invoiceNumber || inv.fileName}
                  </p>
                  <p className="text-xs text-gray-500 mt-0.5">
                    {inv.invoiceDate ? new Date(inv.invoiceDate).toLocaleDateString() : 'Date unknown'}
                    {inv.dueDate ? ` · Due ${new Date(inv.dueDate).toLocaleDateString()}` : ''}
                  </p>
                </div>
                <div className="text-right">
                  <p className="text-sm font-medium text-gray-900 dark:text-gray-100">
                    {inv.currency} {inv.totalAmount.toLocaleString()}
                  </p>
                  <span className={`text-xs px-1.5 py-0.5 rounded font-medium ${STATUS_COLORS[inv.status] ?? ''}`}>
                    {inv.status.replace('_', ' ')}
                  </span>
                </div>
              </div>
              {inv.matchNotes && (
                <p className="mt-2 text-xs text-gray-500 dark:text-gray-400 whitespace-pre-line">{inv.matchNotes}</p>
              )}
            </div>
          ))}
        </div>
      )}

      {activeTab === 'contracts' && (
        <div className="space-y-2">
          {vendor.contracts.length === 0 ? (
            <p className="text-sm text-gray-400">No contracts linked.</p>
          ) : vendor.contracts.map(c => (
            <div key={c.id} className="flex items-center justify-between p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800">
              <div>
                <p className="text-sm font-medium text-gray-900 dark:text-gray-100">{c.fileName}</p>
                <p className="text-xs text-gray-400">{new Date(c.createdAt).toLocaleDateString()} · {(c.fileSizeBytes / 1024).toFixed(0)} KB</p>
              </div>
              <Link to="/app/contracts" className="text-xs text-blue-600 dark:text-blue-400 hover:underline">
                Open in Contracts →
              </Link>
            </div>
          ))}
        </div>
      )}

      {activeTab === 'risk' && (
        <VendorRiskPanel vendorId={vendor.id} vendorName={vendor.name} />
      )}
    </div>
  )
}
