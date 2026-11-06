import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { assetKeys, type AssetDetail, type AssetListItem } from '@/features/assets/api'
import { personKeys, type PersonListItem } from '@/features/people/api'
import type { LicenseMetric } from '@/lib/format'
import { CloseGrantDialog, GrantDialog } from './GrantDialogs'
import { licenseDetail, licenseGrant } from './testData'

const ana: PersonListItem = {
  id: 5,
  source: 'manual',
  displayName: 'Ana',
  email: null,
  jobTitle: null,
  department: null,
  accountEnabled: null,
  isActive: true,
  openAssetCount: 0,
  offboardedOn: null,
  hasOpenOffboarding: false,
}

const server: AssetListItem = {
  id: 7,
  assetTag: 'SRV-01',
  type: 'physical_server',
  status: 'in_use',
  serialNumber: null,
  manufacturer: null,
  model: null,
  currentHolder: null,
}

function renderGrant(metric: LicenseMetric) {
  const client = createTestQueryClient(admin)
  client.setQueryData(personKeys.all, [ana])
  client.setQueryData(assetKeys.all, [server])
  const serverDetail: AssetDetail = {
    ...server,
    purchaseDate: null,
    warrantyEnd: null,
    environment: 'production',
    cpuCores: 16,
    host: null,
    hostedVms: [],
    notes: null,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
  }
  client.setQueryData(assetKeys.detail(server.id), serverDetail)
  renderWithProviders(<GrantDialog license={licenseDetail({ metric })} open onClose={() => {}} />, client)
}

function optionNames(select: HTMLElement): string[] {
  return within(select)
    .getAllByRole('option')
    .map((option) => option.textContent ?? '')
}

describe('GrantDialog', () => {
  it('offers only people for a per-person license', () => {
    renderGrant('per_person')

    expect(screen.queryByLabelText('Conceder a')).not.toBeInTheDocument()
    expect(optionNames(screen.getByLabelText('Pessoa'))).toEqual(['Selecione…', 'Ana'])
    expect(screen.queryByLabelText('Cores')).not.toBeInTheDocument()
  })

  it('offers only assets for a per-core license and suggests the asset cores', async () => {
    renderGrant('per_core')

    expect(screen.queryByLabelText('Conceder a')).not.toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Ativo'), String(server.id))

    expect(await screen.findByDisplayValue('16')).toBe(screen.getByLabelText('Cores'))
  })

  it('offers people and assets for a shared license', () => {
    renderGrant('shared')

    expect(optionNames(screen.getByLabelText('Conceder a'))).toEqual(['Pessoa', 'Ativo'])
  })
})

describe('CloseGrantDialog', () => {
  it('does not send a correction without a note', async () => {
    const onClose = vi.fn()
    renderWithProviders(<CloseGrantDialog grant={licenseGrant()} mode="correct" onClose={onClose} />, createTestQueryClient(admin))

    await userEvent.click(screen.getByRole('button', { name: 'Corrigir' }))

    expect(onClose).not.toHaveBeenCalled()
    expect(screen.getByText(/Corrigir concessão/)).toBeInTheDocument()
  })
})
