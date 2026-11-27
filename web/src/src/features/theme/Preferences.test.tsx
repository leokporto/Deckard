import { act, screen } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { Layout } from '@/app/Layout'
import { NoAccessRoute } from '@/app/RouteElements'
import type { Me } from '@/features/access/useMe'
import { admin, createTestQueryClient, renderWithProviders } from '@/test/render'
import { initTheme, type Theme } from '@/lib/theme'
import { setSystemDark } from '@/test/matchMedia'

// This file reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

const json = (body: unknown, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }))

function mockApi(preferences: () => Promise<Response>) {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
    const url = String(input)
    if (url === '/api/me/preferences') return preferences()
    if (url === '/api/alerts/unread-count') return json({ count: 0 })
    return json({})
  })
}

function renderLayout(client = createTestQueryClient(admin)) {
  return renderWithProviders(
    <Routes>
      <Route element={<Layout />}>
        <Route path="/ativos" element={<p>Conteúdo de ativos</p>} />
      </Route>
    </Routes>,
    client,
    '/ativos',
  )
}

/** The Layout with /api/me loaded and the preference left to the (mocked) API. */
function renderWithUnloadedPreference(me: Me = admin) {
  return renderLayout(createTestQueryClient(me, null, false))
}

const isDark = () => document.documentElement.classList.contains('dark')

describe('Saved theme', () => {
  it('draws the content already in the saved theme', async () => {
    mockApi(() => json({}))
    renderLayout(createTestQueryClient(admin, 'dark' satisfies Theme))

    expect(await screen.findByText('Conteúdo de ativos')).toBeInTheDocument()
    expect(isDark()).toBe(true)
    expect(screen.getByRole('button', { name: 'Tema escuro' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('shows only "Entrando…" while the preference loads', () => {
    mockApi(() => new Promise<Response>(() => {}))
    renderWithUnloadedPreference()

    expect(screen.getByText('Entrando…')).toBeInTheDocument()
    expect(screen.queryByText('Conteúdo de ativos')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Tema escuro' })).not.toBeInTheDocument()
  })

  it('loads the preference from the API before the content', async () => {
    const fetchSpy = mockApi(() => json({ theme: 'dark' }))
    renderWithUnloadedPreference()

    expect(await screen.findByText('Conteúdo de ativos')).toBeInTheDocument()
    expect(isDark()).toBe(true)
    expect(fetchSpy.mock.calls.some(([input]) => String(input) === '/api/me/preferences')).toBe(true)
  })

  it('leaves the no-access screen in the system theme, without theme buttons or a preference request', () => {
    const fetchSpy = mockApi(() => json({ theme: 'dark' }))
    const noRole: Me = { name: 'Ninguém', username: 'ninguem@spin', roles: [] }
    renderWithProviders(<NoAccessRoute />, createTestQueryClient(noRole, null, false), '/sem-acesso')

    expect(isDark()).toBe(false)
    expect(screen.queryByRole('button', { name: 'Tema escuro' })).not.toBeInTheDocument()
    expect(fetchSpy.mock.calls.some(([input]) => String(input) === '/api/me/preferences')).toBe(false)
  })
})

describe('System theme until the first choice', () => {
  it('follows the system live when the user never chose', async () => {
    mockApi(() => json({}))
    setSystemDark(true)
    initTheme()
    renderLayout()

    expect(await screen.findByText('Conteúdo de ativos')).toBeInTheDocument()
    expect(isDark()).toBe(true)
    expect(screen.getByRole('button', { name: 'Tema escuro' })).toHaveAttribute('aria-pressed', 'true')

    act(() => setSystemDark(false))

    expect(isDark()).toBe(false)
    expect(screen.getByRole('button', { name: 'Tema claro' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('ignores the system once a theme is saved', async () => {
    mockApi(() => json({}))
    initTheme()
    renderLayout(createTestQueryClient(admin, 'light'))
    expect(await screen.findByText('Conteúdo de ativos')).toBeInTheDocument()

    act(() => setSystemDark(true))

    expect(isDark()).toBe(false)
    expect(screen.getByRole('button', { name: 'Tema claro' })).toHaveAttribute('aria-pressed', 'true')
  })
})

describe('Preference read failures', () => {
  it.each([500, 503])('draws the content in the system theme when the read fails with %i', async (status) => {
    mockApi(() => json({ title: 'Falha' }, status))
    setSystemDark(true)
    initTheme()
    renderWithUnloadedPreference()

    expect(await screen.findByText('Conteúdo de ativos')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Ativos' })).toBeInTheDocument()
    expect(isDark()).toBe(true)

    act(() => setSystemDark(false))
    expect(isDark()).toBe(false)
  })
})
