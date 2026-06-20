import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { getDashboard } from '@/lib/api'
import type { DashboardSummary } from '@/lib/api'

const STATUS_COLORS: Record<string, string> = {
  pending_match: 'bg-yellow-100 text-yellow-800 dark:bg-yellow-900/30 dark:text-yellow-400',
  mismatch: 'bg-red-100 text-red-800 dark:bg-red-900/30 dark:text-red-400',
  matched: 'bg-blue-100 text-blue-800 dark:bg-blue-900/30 dark:text-blue-400',
  approved: 'bg-green-100 text-green-800 dark:bg-green-900/30 dark:text-green-400',
  disputed: 'bg-orange-100 text-orange-800 dark:bg-orange-900/30 dark:text-orange-400',
}

function StatCard({ label, value, sub }: { label: string; value: number | string; sub?: string }) {
  return (
    <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5">
      <p className="text-xs text-gray-500 dark:text-gray-400 font-medium uppercase tracking-wide">{label}</p>
      <p className="mt-1 text-3xl font-semibold text-gray-900 dark:text-gray-100">{value}</p>
      {sub && <p className="mt-0.5 text-xs text-gray-400">{sub}</p>}
    </div>
  )
}

export default function DashboardPage() {
  const [data, setData] = useState<DashboardSummary | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getDashboard()
      .then(setData)
      .catch((e: Error) => setError(e.message))
  }, [])

  if (error) return (
    <div className="p-8 text-sm text-red-500">{error}</div>
  )

  if (!data) return (
    <div className="p-8 text-sm text-gray-400 dark:text-gray-500">Loading dashboard…</div>
  )

  return (
    <div className="p-8 max-w-5xl mx-auto space-y-8">
      <div>
        <h1 className="text-xl font-semibold text-gray-900 dark:text-gray-100">Procurement Dashboard</h1>
        <p className="mt-1 text-sm text-gray-500 dark:text-gray-400">Overview of vendors, invoices, and spending</p>
      </div>

      {/* Stats */}
      <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-5 gap-4">
        <StatCard label="Total Vendors" value={data.totalVendors} sub={`${data.activeVendors} active`} />
        <StatCard label="Pending Review" value={data.pendingInvoices} sub="invoices need action" />
        <StatCard label="Matched" value={data.matchedInvoices} sub="ready to approve" />
        <StatCard label="Disputed" value={data.disputedInvoices} sub="escalated" />
        <StatCard
          label="Spend This Month"
          value={`$${data.totalSpendThisMonth.toLocaleString('en-US', { maximumFractionDigits: 0 })}`}
          sub="approved invoices"
        />
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        {/* Pending actions */}
        {data.pendingActions.length > 0 && (
          <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5">
            <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100 mb-3">Needs Your Attention</h2>
            <ul className="space-y-2">
              {data.pendingActions.map((action, i) => (
                <li key={i} className="flex items-start gap-2 text-sm">
                  <span className="mt-0.5 w-2 h-2 rounded-full bg-yellow-400 shrink-0" />
                  <Link
                    to={`/app/invoices`}
                    className="text-gray-700 dark:text-gray-300 hover:text-blue-600 dark:hover:text-blue-400"
                  >
                    {action.description}
                  </Link>
                </li>
              ))}
            </ul>
          </div>
        )}

        {/* Recent invoices */}
        <div className="bg-white dark:bg-gray-900 rounded-xl border border-gray-200 dark:border-gray-800 p-5">
          <div className="flex items-center justify-between mb-3">
            <h2 className="text-sm font-semibold text-gray-900 dark:text-gray-100">Recent Invoices</h2>
            <Link to="/app/invoices" className="text-xs text-blue-600 dark:text-blue-400 hover:underline">
              View all →
            </Link>
          </div>
          {data.recentInvoices.length === 0 ? (
            <p className="text-xs text-gray-400">No invoices yet. <Link to="/app/invoices" className="text-blue-600 dark:text-blue-400 hover:underline">Upload one →</Link></p>
          ) : (
            <ul className="space-y-2">
              {data.recentInvoices.map(inv => (
                <li key={inv.id} className="flex items-center justify-between text-sm">
                  <span className="text-gray-700 dark:text-gray-300 truncate max-w-[180px]">{inv.vendorName}</span>
                  <div className="flex items-center gap-2 shrink-0">
                    <span className="text-gray-500 dark:text-gray-400">
                      {inv.currency} {inv.totalAmount.toLocaleString()}
                    </span>
                    <span className={`text-[10px] px-1.5 py-0.5 rounded font-medium ${STATUS_COLORS[inv.status] ?? ''}`}>
                      {inv.status.replace('_', ' ')}
                    </span>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>

      {/* Quick links */}
      <div className="flex gap-3">
        <Link
          to="/app/vendors"
          className="px-4 py-2 text-sm font-medium text-white bg-blue-600 hover:bg-blue-700 rounded-lg transition-colors"
        >
          + Add Vendor
        </Link>
        <Link
          to="/app/invoices"
          className="px-4 py-2 text-sm font-medium text-gray-700 dark:text-gray-300 bg-gray-100 dark:bg-gray-800 hover:bg-gray-200 dark:hover:bg-gray-700 rounded-lg transition-colors"
        >
          Upload Invoice
        </Link>
      </div>
    </div>
  )
}
