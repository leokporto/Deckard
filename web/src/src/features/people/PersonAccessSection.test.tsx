import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders, viewer } from '@/test/render'
import { personAccessesKey } from '@/features/systems/api'
import { accessGrant } from '@/features/systems/testData'
import type { Me } from '@/features/access/useMe'
import { PersonAccessSection } from './PersonAccessSection'

function renderSection(me: Me) {
  const client = createTestQueryClient(me)
  client.setQueryData(personAccessesKey(5), [
    accessGrant(),
    accessGrant({ id: 11, system: { id: 2, name: 'VPN' }, account: 'ana', endDate: '2026-02-01', endReason: 'revocation' }),
    accessGrant({ id: 12, system: { id: 3, name: 'BI' }, account: 'errada', endDate: '2026-01-10', endReason: 'correction', note: 'pessoa errada' }),
  ])
  renderWithProviders(<PersonAccessSection personId={5} />, client)
}

describe('PersonAccessSection', () => {
  it('shows corrections apart from past accesses', () => {
    renderSection(admin)

    expect(within(screen.getByLabelText('Acessos passados')).getByText('VPN')).toBeInTheDocument()
    expect(within(screen.getByLabelText('Acessos passados')).queryByText('BI')).not.toBeInTheDocument()
    expect(within(screen.getByLabelText('Correções')).getByText('BI')).toBeInTheDocument()
  })

  it('keeps the write actions disabled for a Viewer', () => {
    renderSection(viewer)

    expect(screen.getByRole('button', { name: 'Conceder acesso' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Revogar' })).toBeDisabled()
  })
})
