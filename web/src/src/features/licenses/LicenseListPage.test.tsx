import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys } from '@/features/people/api'
import { licenseKeys, type LicenseListItem } from './api'
import { LicenseListPage } from './LicenseListPage'
import { licenseDetail } from './testData'

const usage = licenseDetail().usage

const licenses: LicenseListItem[] = [
  licenseDetail({ id: 1, kind: 'package', name: 'Benefícios de parceiro', metric: null, quantity: null, usage: { ...usage, consumed: null, available: null } }),
  licenseDetail({ id: 2, parentId: 1, name: 'Visual Studio Enterprise', vendor: 'Microsoft' }),
  licenseDetail({ id: 3, name: 'Advanced Installer', usage: { ...usage, consumed: 3, available: -1, overAllocated: true } }),
]

function renderList() {
  const client = createTestQueryClient(admin)
  client.setQueryData(licenseKeys.all, licenses)
  client.setQueryData(personKeys.all, [])
  renderWithProviders(<LicenseListPage />, client)
}

describe('LicenseListPage', () => {
  it('shows the licenses of a package only after expanding it', async () => {
    renderList()
    expect(screen.getByText('Benefícios de parceiro')).toBeInTheDocument()
    expect(screen.queryByText('Visual Studio Enterprise')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Expandir Benefícios de parceiro' }))

    expect(screen.getByText('Visual Studio Enterprise')).toBeInTheDocument()
  })

  it('opens the package of a license found by the search', async () => {
    renderList()

    await userEvent.type(screen.getByPlaceholderText('Buscar por nome ou fornecedor'), 'visual')

    expect(screen.getByText('Benefícios de parceiro')).toBeInTheDocument()
    expect(screen.getByText('Visual Studio Enterprise')).toBeInTheDocument()
    expect(screen.queryByText('Advanced Installer')).not.toBeInTheDocument()
  })

  it('flags an over-allocated license', () => {
    renderList()

    expect(screen.getByText('Sobrealocada')).toBeInTheDocument()
  })
})
