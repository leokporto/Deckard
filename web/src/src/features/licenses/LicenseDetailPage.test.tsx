import { screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { viewer, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys } from '@/features/people/api'
import { licenseKeys, type LicenseDetail } from './api'
import { LicenseDetailPage } from './LicenseDetailPage'
import { licenseDetail } from './testData'

function renderDetail(license: LicenseDetail) {
  const client = createTestQueryClient(viewer)
  client.setQueryData(licenseKeys.detail(license.id), license)
  client.setQueryData(licenseKeys.all, [])
  client.setQueryData(personKeys.all, [])
  renderWithProviders(
    <Routes>
      <Route path="/licencas/:id" element={<LicenseDetailPage />} />
    </Routes>,
    client,
    `/licencas/${license.id}`,
  )
}

const perSeat = (unassignedPaidSeats: number, overrides: Partial<LicenseDetail> = {}) =>
  licenseDetail({
    name: 'Claude Team',
    billing: 'per_seat',
    quantity: 5,
    nextBillingDate: '2026-04-10',
    usage: { ...licenseDetail().usage, consumed: 5 - unassignedPaidSeats, available: unassignedPaidSeats, unassignedPaidSeats },
    ...overrides,
  })

describe('LicenseDetailPage', () => {
  it('warns about a paid seat without owner with the next billing date', () => {
    renderDetail(perSeat(1))

    expect(screen.getByText('1 seat pago sem dono · próxima cobrança em 10/04/2026')).toBeInTheDocument()
  })

  it('shows no warning when every paid seat has an owner', () => {
    renderDetail(perSeat(0))

    expect(screen.queryByText(/sem dono/)).not.toBeInTheDocument()
  })

  it('links to the vendor portal', () => {
    renderDetail(perSeat(0, { portalUrl: 'https://claude.ai/admin' }))

    expect(screen.getByRole('link', { name: 'https://claude.ai/admin' })).toHaveAttribute('href', 'https://claude.ai/admin')
  })
})
