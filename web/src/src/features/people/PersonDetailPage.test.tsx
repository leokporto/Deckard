import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { offboardingDetail, personDetail } from '@/features/offboarding/testData'
import { personKeys, type PersonDetail } from './api'
import { PersonDetailPage } from './PersonDetailPage'

// "Iniciar desligamento" reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

const notOffboarding = { offboardedOn: null, hasOpenOffboarding: false, openOffboardingId: null }

function renderPerson(person: PersonDetail) {
  const client = createTestQueryClient(admin)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(personKeys.detail(person.id), person)
  renderWithProviders(
    <Routes>
      <Route path="/pessoas/:id" element={<PersonDetailPage />} />
      <Route path="/pessoas/:id/desligamento" element={<p>Checklist</p>} />
    </Routes>,
    client,
    `/pessoas/${person.id}`,
  )
}

describe('PersonDetailPage', () => {
  it('offers "Iniciar desligamento" and no "Ver tarefas" when no offboarding is open', () => {
    renderPerson(personDetail(notOffboarding))

    expect(screen.getByRole('button', { name: 'Iniciar desligamento' })).toBeEnabled()
    expect(screen.queryByRole('link', { name: 'Ver tarefas' })).not.toBeInTheDocument()
  })

  it('starts the offboarding only after the confirmation and shows its checklist', async () => {
    // The sections of the page fail to load, which they show; only the POST opens the offboarding.
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation(async (_input, init) =>
      init?.method === 'POST'
        ? new Response(JSON.stringify(offboardingDetail()), { status: 201 })
        : new Response(JSON.stringify({ status: 404, title: 'Não encontrado' }), { status: 404 }),
    )
    const posts = () => fetchSpy.mock.calls.filter(([, init]) => init?.method === 'POST')
    renderPerson(personDetail(notOffboarding))

    await userEvent.click(screen.getByRole('button', { name: 'Iniciar desligamento' }))
    expect(posts()).toHaveLength(0)

    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Iniciar desligamento' }))

    expect(await screen.findByText('Checklist')).toBeInTheDocument()
    expect(posts()).toEqual([['/api/persons/5/offboardings', expect.objectContaining({ method: 'POST' })]])
  })

  it('offers "Ver tarefas" and not "Iniciar desligamento" while an offboarding is open', () => {
    renderPerson(personDetail())

    expect(screen.getByRole('link', { name: 'Ver tarefas' })).toHaveAttribute('href', '/pessoas/5/desligamento')
    expect(screen.queryByRole('button', { name: 'Iniciar desligamento' })).not.toBeInTheDocument()
    expect(screen.queryByText(/Desligada em/)).not.toBeInTheDocument()
  })

  it('shows an offboarded person with the effective date and neither action', () => {
    renderPerson(personDetail({ offboardedOn: '2026-03-15', hasOpenOffboarding: false, openOffboardingId: null }))

    expect(screen.getByText('Desligada em 15/03/2026')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Iniciar desligamento' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Ver tarefas' })).not.toBeInTheDocument()
  })
})
