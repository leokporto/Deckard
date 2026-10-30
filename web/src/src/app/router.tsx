import { Navigate, createBrowserRouter } from 'react-router-dom'
import { Layout } from './Layout'
import { NoAccessRoute } from './RouteElements'
import { AssetDetailPage } from '@/features/assets/AssetDetailPage'
import { AssetListPage } from '@/features/assets/AssetListPage'
import { PeopleListPage } from '@/features/people/PeopleListPage'
import { PersonDetailPage } from '@/features/people/PersonDetailPage'
import { LicenseDetailPage } from '@/features/licenses/LicenseDetailPage'
import { LicenseListPage } from '@/features/licenses/LicenseListPage'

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
      { path: 'licencas', element: <LicenseListPage /> },
      { path: 'licencas/:id', element: <LicenseDetailPage /> },
    ],
  },
])
