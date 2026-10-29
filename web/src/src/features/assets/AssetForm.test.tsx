import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { assetKeys } from './api'
import { AssetFormDialog } from './AssetForm'

function renderForm() {
  const client = createTestQueryClient(admin)
  client.setQueryData(assetKeys.all, [])
  renderWithProviders(<AssetFormDialog open onOpenChange={() => {}} />, client)
}

describe('AssetFormDialog', () => {
  it('shows server fields only for physical and virtual servers', async () => {
    renderForm()
    expect(screen.queryByLabelText('Ambiente')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Cores')).not.toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Tipo'), 'physical_server')
    expect(screen.getByLabelText('Ambiente')).toBeInTheDocument()
    expect(screen.getByLabelText('Cores')).toBeInTheDocument()
  })

  it('shows the host only for virtual servers', async () => {
    renderForm()

    await userEvent.selectOptions(screen.getByLabelText('Tipo'), 'physical_server')
    expect(screen.queryByLabelText('Hospedeiro')).not.toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Tipo'), 'virtual_server')
    expect(screen.getByLabelText('Hospedeiro')).toBeInTheDocument()
  })
})
