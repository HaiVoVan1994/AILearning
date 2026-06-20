import { createBrowserRouter, RouterProvider } from 'react-router-dom'
import LandingPage from '@/pages/landing/LandingPage'
import LoginPage from '@/pages/auth/LoginPage'
import AppLayout from '@/layouts/AppLayout'
import ChatPage from '@/pages/app/ChatPage'
import DocumentQAPage from '@/modules/document-qa/DocumentQAPage'
import KpiEvaluationPage from '@/modules/kpi-evaluation/KpiEvaluationPage'
import InvoicePage from '@/modules/invoice-extraction/InvoicePage'
import HrScreeningPage from '@/modules/hr-screening/HrScreeningPage'
import ContractPage from '@/modules/contract-review/ContractPage'
import ResearchPage from '@/modules/research-agent/ResearchPage'
import SupportPage from '@/modules/support-triage/SupportPage'
import UsagePage from '@/pages/app/UsagePage'
import DashboardPage from '@/pages/procurement/DashboardPage'
import VendorsPage from '@/pages/procurement/VendorsPage'
import VendorProfilePage from '@/pages/procurement/VendorProfilePage'
import InvoicesPage from '@/pages/procurement/InvoicesPage'

const router = createBrowserRouter([
  { path: '/', element: <LandingPage /> },
  { path: '/login', element: <LoginPage /> },
  {
    element: <AppLayout />,
    children: [
      { path: '/app/dashboard', element: <DashboardPage /> },
      { path: '/app/vendors', element: <VendorsPage /> },
      { path: '/app/vendors/:id', element: <VendorProfilePage /> },
      { path: '/app/invoices', element: <InvoicesPage /> },
      { path: '/app/chat', element: <ChatPage /> },
      { path: '/app/documents', element: <DocumentQAPage /> },
      { path: '/app/kpi', element: <KpiEvaluationPage /> },
      { path: '/app/invoice', element: <InvoicePage /> },
      { path: '/app/hr', element: <HrScreeningPage /> },
      { path: '/app/contracts', element: <ContractPage /> },
      { path: '/app/research', element: <ResearchPage /> },
      { path: '/app/support', element: <SupportPage /> },
      { path: '/app/usage', element: <UsagePage /> },
    ],
  },
])

export default function App() {
  return <RouterProvider router={router} />
}
