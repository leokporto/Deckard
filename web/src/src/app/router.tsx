import { Navigate, createBrowserRouter } from 'react-router-dom'
import { Layout } from './Layout'
import { NoAccessRoute } from './RouteElements'
import { AlertsPage } from '@/features/alerts/AlertsPage'
import { AssetDetailPage } from '@/features/assets/AssetDetailPage'
import { AssetListPage } from '@/features/assets/AssetListPage'
import { PeopleListPage } from '@/features/people/PeopleListPage'
import { PersonDetailPage } from '@/features/people/PersonDetailPage'
import { OffboardingPage } from '@/features/offboarding/OffboardingPage'
import { LicenseDetailPage } from '@/features/licenses/LicenseDetailPage'
import { LicenseListPage } from '@/features/licenses/LicenseListPage'
import { SystemDetailPage } from '@/features/systems/SystemDetailPage'
import { SystemListPage } from '@/features/systems/SystemListPage'

export const router = createBrowserRouter([
  { path: '/sem-acesso', element: <NoAccessRoute /> },
  {
    element: <Layout />,
    children: [
      { index: true, element: <Navigate to="/ativos" replace /> },
      { path: 'ativos', element: <AssetListPage /> },
      { path: 'ativos/:id', element: <AssetDetailPage /> },
      { path: 'pessoas', element: <PeopleListPage /> },
      { path: 'pessoas/:id', element: <PersonDetailPage /> },
      { path: 'pessoas/:id/desligamento', element: <OffboardingPage /> },
      { path: 'licencas', element: <LicenseListPage /> },
      { path: 'licencas/:id', element: <LicenseDetailPage /> },
      { path: 'sistemas', element: <SystemListPage /> },
      { path: 'sistemas/:id', element: <SystemDetailPage /> },
      { path: 'avisos', element: <AlertsPage /> },
    ],
  },
])
