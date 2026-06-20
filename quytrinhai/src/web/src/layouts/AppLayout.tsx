import { NavLink, Outlet, Link, Navigate } from 'react-router-dom'
import { useAuthStore } from '@/lib/authStore'

const PROCUREMENT_NAV = [
  { to: '/app/dashboard', label: 'Dashboard' },
  { to: '/app/vendors', label: 'Vendors' },
  { to: '/app/invoices', label: 'Invoices' },
]

const TOOLS_NAV = [
  { to: '/app/chat', label: 'Chat' },
  { to: '/app/documents', label: 'Documents' },
  { to: '/app/kpi', label: 'KPI Evaluation' },
  { to: '/app/invoice', label: 'Invoice OCR' },
  { to: '/app/hr', label: 'HR Screening' },
  { to: '/app/contracts', label: 'Contracts' },
  { to: '/app/research', label: 'Research Agent' },
  { to: '/app/support', label: 'Support Triage' },
]

function NavItem({ to, label }: { to: string; label: string }) {
  return (
    <NavLink
      to={to}
      className={({ isActive }) =>
        `block px-4 py-2 text-sm transition-colors ${
          isActive
            ? 'bg-blue-50 dark:bg-blue-950/40 text-blue-600 dark:text-blue-400 font-medium border-r-2 border-blue-600 dark:border-blue-400'
            : 'text-gray-600 dark:text-gray-400 hover:bg-gray-100 dark:hover:bg-gray-800 hover:text-gray-900 dark:hover:text-gray-100'
        }`
      }
    >
      {label}
    </NavLink>
  )
}

export default function AppLayout() {
  const { token, email, clearAuth } = useAuthStore()

  if (!token) return <Navigate to="/login" replace />

  return (
    <div className="flex h-screen bg-white dark:bg-gray-950">
      <nav className="w-52 shrink-0 border-r border-gray-200 dark:border-gray-800 flex flex-col">
        <div className="h-14 px-4 flex items-center border-b border-gray-200 dark:border-gray-800 shrink-0">
          <Link
            to="/"
            className="font-semibold text-sm text-gray-900 dark:text-gray-100 hover:text-blue-600 dark:hover:text-blue-400 transition-colors"
          >
            QuyTrinhAI
          </Link>
        </div>

        <div className="flex-1 py-2 overflow-y-auto">
          <p className="px-4 pt-1 pb-1 text-[10px] font-semibold uppercase tracking-wider text-gray-400 dark:text-gray-500">
            Procurement
          </p>
          {PROCUREMENT_NAV.map(({ to, label }) => (
            <NavItem key={to} to={to} label={label} />
          ))}

          <div className="mx-4 my-2 border-t border-gray-100 dark:border-gray-800" />

          <p className="px-4 pt-1 pb-1 text-[10px] font-semibold uppercase tracking-wider text-gray-400 dark:text-gray-500">
            AI Tools
          </p>
          {TOOLS_NAV.map(({ to, label }) => (
            <NavItem key={to} to={to} label={label} />
          ))}

          <div className="mx-4 my-2 border-t border-gray-100 dark:border-gray-800" />

          <p className="px-4 pt-1 pb-1 text-[10px] font-semibold uppercase tracking-wider text-gray-400 dark:text-gray-500">
            Platform
          </p>
          <NavItem to="/app/usage" label="Usage" />
        </div>

        <div className="p-4 border-t border-gray-200 dark:border-gray-800 shrink-0 space-y-2">
          <Link
            to="/"
            className="block text-xs text-gray-400 hover:text-gray-600 dark:hover:text-gray-300 transition-colors"
          >
            ← Home
          </Link>
          <p className="text-xs text-gray-400 truncate" title={email ?? ''}>{email}</p>
          <button
            onClick={clearAuth}
            className="text-xs text-red-500 hover:text-red-600 dark:hover:text-red-400 transition-colors"
          >
            Sign out
          </button>
        </div>
      </nav>

      <div className="flex-1 min-w-0 overflow-y-auto">
        <Outlet />
      </div>
    </div>
  )
}
