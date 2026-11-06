import { screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personDetail } from '@/features/offboarding/testData'
import { personKeys, type PersonDetail } from './api'
import { PersonDetailPage } from './PersonDetailPage'

function renderPerson(person: PersonDetail) {
  const client = createTestQueryClient(admin)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(personKeys.detail(person.id), person)
  renderWithProviders(
    <Routes>
      <Route path="/pessoas/:id" element={<PersonDetailPage />} />
    </Routes>,
    client,
    `/pessoas/${person.id}`,
  )
}

describe('PersonDetailPage', () => {
  it('shows an offboarded person with the effective date and without "Ver tarefas"', () => {
    renderPerson(personDetail({ offboardedOn: '2026-03-15', hasOpenOffboarding: false, openOffboardingId: null }))

    expect(screen.getByText('Desligada em 15/03/2026')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Ver tarefas' })).not.toBeInTheDocument()
  })

  it('offers "Ver tarefas" and the open offboarding for a person being offboarded', () => {
    renderPerson(personDetail())

    expect(screen.getByRole('button', { name: 'Ver tarefas' })).toBeEnabled()
    expect(screen.getByRole('link', { name: 'Ver desligamento' })).toBeInTheDocument()
    expect(screen.queryByText(/Desligada em/)).not.toBeInTheDocument()
  })
})
