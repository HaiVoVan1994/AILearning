import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { listVendors, createVendor } from '@/lib/api'
import type { VendorSummary } from '@/lib/api'

const CATEGORIES = ['software', 'hardware', 'services', 'consulting', 'office', 'logistics', 'other']

const STATUS_BADGE: Record<string, string> = {
  active: 'bg-green-100 text-green-700 dark:bg-green-900/30 dark:text-green-400',
  inactive: 'bg-gray-100 text-gray-500 dark:bg-gray-800 dark:text-gray-400',
  blacklisted: 'bg-red-100 text-red-700 dark:bg-red-900/30 dark:text-red-400',
}

export default function VendorsPage() {
  const [vendors, setVendors] = useState<VendorSummary[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [showForm, setShowForm] = useState(false)

  // Form state
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [phone, setPhone] = useState('')
  const [category, setCategory] = useState('services')
  const [saving, setSaving] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  useEffect(() => {
    listVendors()
      .then(setVendors)
      .catch((e: Error) => setError(e.message))
      .finally(() => setLoading(false))
  }, [])

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault()
    setFormError(null)
    setSaving(true)
    try {
      const vendor = await createVendor({ name, email: email || undefined, phone: phone || undefined, category })
      setVendors(prev => [vendor, ...prev])
      setName(''); setEmail(''); setPhone(''); setCategory('services')
      setShowForm(false)
    } catch (err) {
      setFormError((err as Error).message)
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="p-8 max-w-4xl mx-auto space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">Vendors</h1>
          <p className="mt-1 text-sm text-gray-500 dark:text-gray-400">Manage your supplier relationships</p>
        </div>
        <button
          onClick={() => setShowForm(s => !s)}
          className="px-4 py-2 text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 rounded-lg transition-colors"
        >
          {showForm ? 'Cancel' : '+ Add Vendor'}
        </button>
      </div>

      {/* Add vendor form */}
      {showForm && (
        <form onSubmit={handleCreate} className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5 space-y-4">
          <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100">New Vendor</h2>
          {formError && <p className="text-sm text-red-600 dark:text-red-400">{formError}</p>}
          <div className="grid grid-cols-2 gap-4">
            <div className="space-y-1">
              <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Name *</label>
              <input
                required value={name} onChange={e => setName(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                placeholder="Công ty ABC"
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Category</label>
              <select
                value={category} onChange={e => setCategory(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
              >
                {CATEGORIES.map(c => <option key={c} value={c}>{c}</option>)}
              </select>
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Email</label>
              <input
                type="email" value={email} onChange={e => setEmail(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                placeholder="contact@vendor.com"
              />
            </div>
            <div className="space-y-1">
              <label className="text-xs font-medium text-gray-700 dark:text-gray-300">Phone</label>
              <input
                value={phone} onChange={e => setPhone(e.target.value)}
                className="w-full px-3 py-2 text-sm border border-gray-200 dark:border-gray-700 rounded-lg bg-white dark:bg-gray-800 text-gray-900 dark:text-gray-100 focus:outline-none focus:ring-2 focus:ring-blue-500"
                placeholder="+84 xxx xxx xxx"
              />
            </div>
          </div>
          <button
            type="submit" disabled={saving}
            className="px-4 py-2 text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 disabled:opacity-50 rounded-lg transition-colors"
          >
            {saving ? 'Saving…' : 'Create Vendor'}
          </button>
        </form>
      )}

      {/* Vendor list */}
      {loading ? (
        <p className="text-sm text-gray-400">Loading…</p>
      ) : error ? (
        <p className="text-sm text-red-500">{error}</p>
      ) : vendors.length === 0 ? (
        <div className="text-center py-16 text-gray-400">
          <p className="text-sm">No vendors yet.</p>
          <button onClick={() => setShowForm(true)} className="mt-2 text-sm text-blue-600 dark:text-blue-400 hover:underline">
            Add your first vendor →
          </button>
        </div>
      ) : (
        <div className="space-y-2">
          {vendors.map(v => (
            <Link
              key={v.id}
              to={`/app/vendors/${v.id}`}
              className="flex items-center justify-between p-4 bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 hover:border-blue-300 dark:hover:border-blue-700 transition-colors"
            >
              <div className="flex items-center gap-3">
                <div className="w-9 h-9 rounded-lg bg-gray-100 dark:bg-gray-800 flex items-center justify-center text-sm font-semibold text-gray-600 dark:text-gray-300">
                  {v.name[0].toUpperCase()}
                </div>
                <div>
                  <p className="text-sm font-medium text-gray-900 dark:text-gray-100">{v.name}</p>
                  <p className="text-xs text-gray-400 capitalize">{v.category}{v.email ? ` · ${v.email}` : ''}</p>
                </div>
              </div>
              <div className="flex items-center gap-4">
                <div className="text-right hidden sm:block">
                  <p className="text-xs text-gray-500">{v.contractCount} contract{v.contractCount !== 1 ? 's' : ''}</p>
                  <p className="text-xs text-gray-500">{v.invoiceCount} invoice{v.invoiceCount !== 1 ? 's' : ''}</p>
                </div>
                <span className={`text-xs px-2 py-0.5 rounded-full font-medium ${STATUS_BADGE[v.status] ?? ''}`}>
                  {v.status}
                </span>
              </div>
            </Link>
          ))}
        </div>
      )}
    </div>
  )
}
