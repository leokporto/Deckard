import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys } from '@/features/people/api'
import { licenseKeys } from './api'
import { LicenseFormDialog } from './LicenseForm'

function renderForm() {
  const client = createTestQueryClient(admin)
  client.setQueryData(personKeys.all, [])
  client.setQueryData(licenseKeys.all, [])
  renderWithProviders(<LicenseFormDialog open onOpenChange={() => {}} />, client)
}

// The name stays empty in every test, so the form never reaches the API.
const save = () => userEvent.click(screen.getByRole('button', { name: 'Salvar' }))

describe('LicenseFormDialog', () => {
  it('requires the quantity except for shared licenses', async () => {
    renderForm()
    const message = 'A quantidade é obrigatória, exceto em licença compartilhada.'

    await userEvent.selectOptions(screen.getByLabelText('Métrica'), 'per_person')
    await save()
    expect(await screen.findByText(message)).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Métrica'), 'shared')
    await save()
    expect(screen.getByLabelText('Quantidade (opcional)')).toBeInTheDocument()
    expect(screen.queryByText(message)).not.toBeInTheDocument()
  })

  it('refuses an OEM license per person', async () => {
    renderForm()

    await userEvent.selectOptions(screen.getByLabelText('Métrica'), 'per_person')
    await userEvent.selectOptions(screen.getByLabelText('Origem'), 'oem')
    await save()

    expect(await screen.findByText('Licença OEM deve ser por dispositivo ou por core.')).toBeInTheDocument()
  })

  it('requires the next billing date for a per-seat license', async () => {
    renderForm()

    await userEvent.selectOptions(screen.getByLabelText('Cobrança'), 'per_seat')
    await save()

    expect(await screen.findByText('Licença por seat precisa da próxima data de cobrança.')).toBeInTheDocument()
  })

  it('requires the period when a cost is given', async () => {
    renderForm()

    await userEvent.type(screen.getByLabelText('Custo (R$)'), '120,50')
    await save()

    expect(await screen.findByText('Informe a periodicidade do custo.')).toBeInTheDocument()
  })

  it('requires an http(s) portal link', async () => {
    renderForm()

    await userEvent.type(screen.getByLabelText('Portal do fornecedor'), 'portal.vendor.com')
    await save()

    expect(await screen.findByText('Informe um endereço completo começando com http:// ou https://.')).toBeInTheDocument()
  })
})
