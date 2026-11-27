import { screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { Layout } from '@/app/Layout'
import type { Me } from '@/features/access/useMe'
import { admin, createTestQueryClient, renderWithProviders, viewer } from '@/test/render'
import { alertKeys } from './api'

function renderLayout(me: Me, unread: number) {
  const client = createTestQueryClient(me)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(alertKeys.unreadCount, { count: unread })
  renderWithProviders(
    <Routes>
      <Route element={<Layout />}>
        <Route path="/ativos" element={<p>Ativos</p>} />
      </Route>
    </Routes>,
    client,
    '/ativos',
  )
}

describe('Unread alert count', () => {
  it('shows the unread count next to "Avisos" for an Admin', () => {
    renderLayout(admin, 3)

    expect(screen.getByRole('link', { name: /Avisos/ })).toHaveAttribute('href', '/avisos')
    expect(screen.getByLabelText('3 avisos não lidos')).toHaveTextContent('3')
  })

  it('hides the count at zero', () => {
    renderLayout(admin, 0)

    expect(screen.getByRole('link', { name: 'Avisos' })).toBeInTheDocument()
    expect(screen.queryByLabelText(/avisos não lidos/)).not.toBeInTheDocument()
  })

  it('shows neither the menu nor the count to a Viewer', () => {
    renderLayout(viewer, 3)

    expect(screen.queryByRole('link', { name: /Avisos/ })).not.toBeInTheDocument()
    expect(screen.queryByLabelText(/avisos não lidos/)).not.toBeInTheDocument()
  })
})
