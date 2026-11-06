import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders, viewer } from '@/test/render'
import type { Me } from '@/features/access/useMe'
import { personKeys } from '@/features/people/api'
import { offboardingKeys, type OffboardingDetail } from './api'
import { OffboardingPage, manualSeatWarning } from './OffboardingPage'
import { offboardingDetail, offboardingTask, personDetail } from './testData'

function renderPage(offboarding: OffboardingDetail, me: Me = admin) {
  const client = createTestQueryClient(me)
  // The seeded data must not be refetched: tests never reach the API (MSAL is stubbed).
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(personKeys.detail(5), personDetail())
  client.setQueryData(offboardingKeys.detail(offboarding.id), offboarding)
  renderWithProviders(
    <Routes>
      <Route path="/pessoas/:id/desligamento" element={<OffboardingPage />} />
    </Routes>,
    client,
    '/pessoas/5/desligamento',
  )
}

const typical = offboardingDetail({
  tasks: [
    offboardingTask({ id: 1, status: 'done', resolvedBy: 'admin@spin', resolvedAt: '2026-03-11T12:00:00Z' }),
    offboardingTask({
      id: 2,
      kind: 'reduce_seat',
      item: { kind: 'license_grant', id: 7, label: 'Claude Team', isOpen: true, licenseSource: 'manual' },
      dueDate: '2026-04-05',
    }),
    offboardingTask({
      id: 3,
      kind: 'reduce_seat',
      item: { kind: 'license_grant', id: 8, label: 'Microsoft 365', isOpen: true, licenseSource: 'entra' },
    }),
    offboardingTask({
      id: 4,
      kind: 'revoke_access',
      item: { kind: 'access_grant', id: 9, label: 'ERP · joao', isOpen: true, licenseSource: null },
      status: 'not_applicable',
      justification: 'sistema descontinuado',
      resolvedBy: 'admin@spin',
      resolvedAt: '2026-03-11T12:00:00Z',
    }),
    offboardingTask({ id: 5, kind: 'remove_license', item: { kind: 'license_grant', id: 7, label: 'Claude Team', isOpen: true, licenseSource: null } }),
    offboardingTask({ id: 6, kind: 'transfer_holder', item: { kind: 'license', id: 3, label: 'VS Enterprise', isOpen: true, licenseSource: null } }),
  ],
})

describe('OffboardingPage', () => {
  it('shows the progress and the seat details', () => {
    renderPage(typical)

    expect(screen.getByLabelText('Andamento')).toHaveTextContent('2 / 6')
    expect(screen.getByText('até 05/04/2026')).toBeInTheDocument()
    expect(screen.getByText('sem data de cobrança')).toBeInTheDocument()
    expect(screen.getAllByText(manualSeatWarning)).toHaveLength(1)
    expect(screen.getByText('sistema descontinuado')).toBeInTheDocument()
  })

  it('does not send "não se aplica" without a justification', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    renderPage(offboardingDetail())

    await userEvent.click(screen.getByRole('button', { name: 'Não se aplica' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Confirmar' }))

    expect(await screen.findByText('Informe a justificativa.')).toBeInTheDocument()
    expect(fetchSpy).not.toHaveBeenCalled()
    fetchSpy.mockRestore()
  })

  it('lets a Viewer see the checklist with every action disabled', () => {
    renderPage(typical, viewer)

    expect(screen.getAllByText('Claude Team', { selector: 'div' })).toHaveLength(2)
    for (const name of ['Executada', 'Não se aplica', 'Reabrir']) {
      for (const button of screen.getAllByRole('button', { name })) expect(button).toBeDisabled()
    }
  })
})
