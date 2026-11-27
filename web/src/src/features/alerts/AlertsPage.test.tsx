import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { alertKeys, syncKeys, type AlertItem } from './api'
import { AlertsPage } from './AlertsPage'
import { devTest, overAllocated, packageEnd } from './testData'

// This file reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

function renderPage(open: AlertItem[], closed: AlertItem[] = []) {
  const client = createTestQueryClient(admin)
  client.setDefaultOptions({ queries: { retry: false, staleTime: Infinity } })
  client.setQueryData(alertKeys.list({ status: 'open' }), open)
  client.setQueryData(alertKeys.list({ status: 'closed' }), closed)
  client.setQueryData(syncKeys.last, { run: null })
  renderWithProviders(<AlertsPage />, client, '/avisos')
}

describe('AlertsPage', () => {
  it('lists the open alerts in the order the API returns them', () => {
    renderPage([devTest(), overAllocated(), packageEnd()])

    const titles = screen.getAllByRole('article').map((a) => a.getAttribute('aria-label'))
    expect(titles).toEqual([
      'Visual Studio: licença de desenvolvimento e teste em servidor de produção',
      'Office: concedida acima da quantidade',
      'Pacote Benefícios Parceiro: validade vence em 25 dias (30/06/2027)',
    ])
    expect(within(screen.getAllByRole('article')[0]).getByText('Crítico')).toBeInTheDocument()
  })

  it('marks one alert as read', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(null, { status: 204 }))
    renderPage([overAllocated()])

    await userEvent.click(screen.getByRole('button', { name: 'Marcar como lido' }))

    expect(fetchSpy).toHaveBeenCalledWith('/api/alerts/1/read', expect.objectContaining({ method: 'POST' }))
  })

  it('marks every alert as read at once', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(JSON.stringify({ marked: 2 }), { status: 200 }))
    renderPage([overAllocated(), devTest()])

    await userEvent.click(screen.getByRole('button', { name: 'Marcar todos como lidos' }))

    expect(fetchSpy).toHaveBeenCalledWith('/api/alerts/read-all', expect.objectContaining({ method: 'POST' }))
  })

  it('shows a read alert without the button', () => {
    renderPage([overAllocated({ read: true })])

    const card = screen.getByRole('article')
    expect(within(card).getByText('Lido')).toBeInTheDocument()
    expect(within(card).queryByRole('button', { name: 'Marcar como lido' })).not.toBeInTheDocument()
  })

  it('shows the reason of a closed alert in the history', async () => {
    renderPage([], [overAllocated({ closedAt: '2026-03-16T06:00:00Z', closeReason: 'resolved' })])

    await userEvent.click(screen.getByRole('tab', { name: 'Histórico' }))

    expect(await screen.findByText(/Condição resolvida/)).toBeInTheDocument()
  })
})
