import { fireEvent, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { personKeys } from '@/features/people/api'
import { offboardingKeys, type MissingItems, type OffboardingDetail } from './api'
import { CompleteDialog } from './CompleteDialog'
import { OffboardingPage } from './OffboardingPage'
import { offboardingDetail, offboardingTask, personDetail } from './testData'

// This file reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

function client() {
  const queryClient = createTestQueryClient(admin)
  queryClient.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  return queryClient
}

function renderPage(offboarding: OffboardingDetail) {
  const queryClient = client()
  queryClient.setQueryData(personKeys.detail(5), personDetail())
  queryClient.setQueryData(offboardingKeys.detail(offboarding.id), offboarding)
  renderWithProviders(
    <Routes>
      <Route path="/pessoas/:id/desligamento" element={<OffboardingPage />} />
    </Routes>,
    queryClient,
    '/pessoas/5/desligamento',
  )
}

const resolved = offboardingDetail({ tasks: [offboardingTask({ status: 'done', resolvedBy: 'admin@spin', resolvedAt: '2026-03-11T12:00:00Z' })] })

describe('Desligar', () => {
  it('is unavailable while a task is pending', () => {
    renderPage(offboardingDetail())

    expect(screen.getByRole('button', { name: 'Desligar' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Atualizar checklist' })).toBeEnabled()
  })

  it('shows the items without a task of a refusal and offers to refresh the checklist', async () => {
    const missing: MissingItems = {
      pendingTasks: [],
      itemsWithoutTask: [
        { kind: 'revoke_access', item: { kind: 'access_grant', id: 31, label: 'VPN · joao.vpn', isOpen: true, licenseSource: null } },
      ],
    }
    vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response(JSON.stringify({ status: 409, title: 'Conflito', detail: 'Há tarefas pendentes.', missing }), { status: 409 }),
    )
    renderWithProviders(<CompleteDialog offboarding={resolved} open onClose={() => {}} />, client())

    await userEvent.click(screen.getByRole('button', { name: 'Desligar' }))

    expect(await screen.findByText('Itens sem tarefa')).toBeInTheDocument()
    expect(screen.getByText('Revogar o acesso — VPN · joao.vpn')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Atualizar checklist' })).toBeInTheDocument()
  })

  it('does not send a future effective date', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')
    renderWithProviders(<CompleteDialog offboarding={resolved} open onClose={() => {}} />, client())

    fireEvent.change(screen.getByLabelText('Data efetiva'), { target: { value: '2999-01-01' } })
    await userEvent.click(screen.getByRole('button', { name: 'Desligar' }))

    expect(fetchSpy).not.toHaveBeenCalled()
  })
})
