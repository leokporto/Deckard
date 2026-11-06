import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys, type PersonListItem } from '@/features/people/api'
import { CloseAccessDialog, GrantAccessDialog } from './AccessDialogs'
import { systemKeys } from './api'
import { accessGrant, accessSystem } from './testData'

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

function optionNames(select: HTMLElement): string[] {
  return within(select)
    .getAllByRole('option')
    .map((option) => option.textContent ?? '')
}

describe('GrantAccessDialog', () => {
  it('offers only active systems', () => {
    const client = createTestQueryClient(admin)
    client.setQueryData(systemKeys.all, [accessSystem(), accessSystem({ id: 2, name: 'Legado', isActive: false })])
    client.setQueryData(personKeys.all, [ana])
    renderWithProviders(<GrantAccessDialog open onClose={() => {}} personId={5} />, client)

    expect(optionNames(screen.getByLabelText('Sistema'))).toEqual(['Selecione…', 'ERP'])
    expect(screen.queryByLabelText('Pessoa')).not.toBeInTheDocument()
  })

  it('does not send without an account', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    const client = createTestQueryClient(admin)
    client.setQueryData(systemKeys.all, [accessSystem()])
    client.setQueryData(personKeys.all, [ana])
    renderWithProviders(<GrantAccessDialog open onClose={() => {}} personId={5} />, client)

    await userEvent.selectOptions(screen.getByLabelText('Sistema'), 'ERP')
    await userEvent.click(screen.getByRole('button', { name: 'Conceder' }))

    expect(fetchSpy).not.toHaveBeenCalled()
    fetchSpy.mockRestore()
  })
})

describe('CloseAccessDialog', () => {
  it('does not send a correction without a note', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    renderWithProviders(<CloseAccessDialog grant={accessGrant()} mode="correct" onClose={() => {}} />, createTestQueryClient(admin))

    await userEvent.click(screen.getByRole('button', { name: 'Corrigir' }))

    expect(fetchSpy).not.toHaveBeenCalled()
    fetchSpy.mockRestore()
  })
})
