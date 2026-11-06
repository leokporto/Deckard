import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys, type PersonListItem } from './api'
import { PeopleListPage } from './PeopleListPage'

function person(id: number, displayName: string, overrides: Partial<PersonListItem> = {}): PersonListItem {
  return {
    id,
    source: 'manual',
    displayName,
    email: null,
    jobTitle: null,
    department: null,
    accountEnabled: null,
    isActive: true,
    openAssetCount: 0,
    offboardedOn: null,
    hasOpenOffboarding: false,
    ...overrides,
  }
}

function renderList() {
  const client = createTestQueryClient(admin)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(personKeys.all, [
    person(1, 'Ana'),
    person(2, 'Carla', { offboardedOn: '2026-03-01' }),
    person(3, 'João', { hasOpenOffboarding: true }),
  ])
  renderWithProviders(<PeopleListPage />, client)
}

describe('PeopleListPage', () => {
  it('shows the offboarding situation of each person', () => {
    renderList()

    expect(screen.getByText('Desligada em 01/03/2026')).toBeInTheDocument()
    expect(screen.getByText('Desligamento aberto')).toBeInTheDocument()
  })

  it('filters the offboarded people', async () => {
    renderList()

    await userEvent.selectOptions(screen.getByLabelText('Desligamento'), 'Desligadas')

    expect(screen.getByText('Carla')).toBeInTheDocument()
    expect(screen.queryByText('Ana')).not.toBeInTheDocument()
    expect(screen.queryByText('João')).not.toBeInTheDocument()
  })

  it('filters the people with an open offboarding', async () => {
    renderList()

    await userEvent.selectOptions(screen.getByLabelText('Desligamento'), 'Com desligamento aberto')

    expect(screen.getByText('João')).toBeInTheDocument()
    expect(screen.queryByText('Carla')).not.toBeInTheDocument()
  })
})
