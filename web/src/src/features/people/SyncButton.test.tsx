import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { toast } from 'sonner'
import { syncKeys, type SyncRun } from '@/features/alerts/api'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { SyncButton } from './SyncButton'

// This file reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

const acceptedAt = '2026-03-15T12:00:00.1234567+00:00'

function syncRun(overrides: Partial<SyncRun> = {}): SyncRun {
  return {
    id: 1,
    startedAt: '2026-03-15T12:00:00.124+00:00',
    finishedAt: '2026-03-15T12:00:05+00:00',
    triggeredBy: 'admin@spin',
    status: 'succeeded',
    createdCount: 1,
    updatedCount: 0,
    disabledCount: 0,
    licensesCreated: 0,
    licensesUpdated: 0,
    licensesDeactivated: 0,
    grantsOpened: 0,
    grantsClosed: 0,
    errorMessage: null,
    ...overrides,
  }
}

const json = (body: unknown, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }))

/** Answers the routine endpoints: accepted, running once, then idle, then the given last run. */
function mockRoutine(last: SyncRun | null) {
  let statusCalls = 0
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
    const url = String(input)
    if (url === '/api/routine/run') return json({ acceptedAt, triggeredBy: 'admin@spin' }, 202)
    if (url === '/api/routine/status') return json({ running: statusCalls++ === 0, startedAt: acceptedAt, triggeredBy: 'admin@spin' })
    if (url === '/api/sync/entra/last') return json({ run: last })
    return json([])
  })
}

function renderButton(last: SyncRun | null = null) {
  const client = createTestQueryClient(admin)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(syncKeys.last, { run: last })
  renderWithProviders(<SyncButton pollMs={5} />, client)
}

describe('SyncButton', () => {
  it('starts the routine, waits for the evaluation and shows the sync summary', async () => {
    const info = vi.spyOn(toast, 'info')
    const success = vi.spyOn(toast, 'success')
    const fetchSpy = mockRoutine(syncRun())
    renderButton()

    await userEvent.click(screen.getByRole('button', { name: 'Executar rotina (sincronizar e avaliar)' }))

    await vi.waitFor(() => expect(success).toHaveBeenCalledWith(expect.stringContaining('Rotina concluída: pessoas: 1 criadas')))
    expect(info).toHaveBeenCalledWith('Rotina iniciada.')
    expect(fetchSpy.mock.calls.filter(([url]) => url === '/api/routine/status').length).toBe(2)
  })

  it('says the sync did not run when no run started after the trigger', async () => {
    const info = vi.spyOn(toast, 'info')
    mockRoutine(syncRun({ startedAt: '2026-03-15T11:00:00+00:00' }))
    renderButton()

    await userEvent.click(screen.getByRole('button', { name: 'Executar rotina (sincronizar e avaliar)' }))

    await vi.waitFor(() =>
      expect(info).toHaveBeenCalledWith('Avisos atualizados; a sincronização não rodou porque outra estava em andamento.'),
    )
  })

  it('shows the refusal when a run is already in progress', async () => {
    const error = vi.spyOn(toast, 'error')
    vi.spyOn(globalThis, 'fetch').mockImplementation(() =>
      json({ status: 409, title: 'Rotina em andamento', detail: 'Já há uma execução da rotina em andamento.' }, 409),
    )
    renderButton()

    await userEvent.click(screen.getByRole('button', { name: 'Executar rotina (sincronizar e avaliar)' }))

    await vi.waitFor(() => expect(error).toHaveBeenCalled())
  })

  it('labels the scheduled run as "agendada"', () => {
    renderButton(syncRun({ triggeredBy: 'scheduler' }))

    expect(screen.getByText(/Última sincronização \(agendada\)/)).toBeInTheDocument()
  })
})
