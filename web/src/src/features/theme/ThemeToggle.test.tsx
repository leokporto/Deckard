import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { toast } from 'sonner'
import { Layout } from '@/app/Layout'
import type { Me } from '@/features/access/useMe'
import { initTheme } from '@/lib/theme'
import { setSystemDark } from '@/test/matchMedia'
import { admin, createTestQueryClient, renderWithProviders, viewer } from '@/test/render'

// This file reaches apiFetch, so MSAL hands out a fake token instead of the stub of test/setup.ts.
vi.mock('@/app/auth', () => ({
  apiScopes: [],
  msal: { getActiveAccount: () => null, acquireTokenSilent: async () => ({ accessToken: 'token' }) },
  ensureSignedIn: async () => true,
}))

afterEach(() => vi.restoreAllMocks())

const json = (body: unknown, status = 200) => Promise.resolve(new Response(JSON.stringify(body), { status }))

/** Echoes PUT /api/me/preferences and answers the unread count; returns the spy to inspect the PUTs. */
function mockApi() {
  return vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
    const url = String(input)
    if (url === '/api/me/preferences' && init?.method === 'PUT') return json(JSON.parse(String(init.body)))
    if (url === '/api/alerts/unread-count') return json({ count: 0 })
    return json({})
  })
}

function preferencePuts(spy: ReturnType<typeof mockApi>) {
  return spy.mock.calls
    .filter(([input, init]) => String(input) === '/api/me/preferences' && init?.method === 'PUT')
    .map(([, init]) => JSON.parse(String(init?.body)) as { theme: string })
}

function renderLayout(me: Me = admin) {
  return renderWithProviders(
    <Routes>
      <Route element={<Layout />}>
        <Route path="/ativos" element={<p>Ativos</p>} />
      </Route>
    </Routes>,
    createTestQueryClient(me),
    '/ativos',
  )
}

const lightButton = () => screen.getByRole('button', { name: 'Tema claro' })
const darkButton = () => screen.getByRole('button', { name: 'Tema escuro' })
const isDark = () => document.documentElement.classList.contains('dark')

describe('Theme toggle', () => {
  it('switches to Nord at once and saves the choice', async () => {
    const fetchSpy = mockApi()
    renderLayout()
    expect(isDark()).toBe(false)

    await userEvent.click(darkButton())

    expect(isDark()).toBe(true)
    expect(darkButton()).toHaveAttribute('aria-pressed', 'true')
    expect(lightButton()).toHaveAttribute('aria-pressed', 'false')
    await waitFor(() => expect(preferencePuts(fetchSpy)).toEqual([{ theme: 'dark' }]))
  })

  it('names both buttons and shows the hint on focus', async () => {
    mockApi()
    renderLayout()

    await userEvent.tab()
    while (document.activeElement !== lightButton()) await userEvent.tab()

    expect((await screen.findAllByText('Tema claro')).length).toBeGreaterThan(0)
    expect(darkButton()).toBeInTheDocument()
  })

  it('does nothing when the active theme is clicked', async () => {
    const fetchSpy = mockApi()
    renderLayout()

    await userEvent.click(lightButton())

    expect(isDark()).toBe(false)
    expect(preferencePuts(fetchSpy)).toEqual([])
  })

  it('shows the logo of the active theme instead of the "Deckard" text', async () => {
    mockApi()
    renderLayout()
    const banner = screen.getByRole('banner')

    expect(within(banner).getByRole('img', { name: 'Deckard' })).toHaveAttribute('src', '/deckardw.png')

    await userEvent.click(darkButton())

    expect(within(banner).getByRole('img', { name: 'Deckard' })).toHaveAttribute('src', '/deckardb.png')
  })

  it.each([
    ['Admin', admin],
    ['Viewer', viewer],
  ])('shows the same buttons to a %s', (_role, me) => {
    mockApi()
    renderLayout(me)

    expect(lightButton()).toBeInTheDocument()
    expect(darkButton()).toBeInTheDocument()
  })

  it('works from the keyboard', async () => {
    mockApi()
    renderLayout()

    darkButton().focus()
    await userEvent.keyboard('{Enter}')
    expect(isDark()).toBe(true)

    lightButton().focus()
    await userEvent.keyboard(' ')
    expect(isDark()).toBe(false)
  })
})

describe('Theme save failures', () => {
  const failingPut = () =>
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = String(input)
      if (url === '/api/me/preferences' && init?.method === 'PUT') return json({ title: 'Banco indisponível' }, 503)
      if (url === '/api/alerts/unread-count') return json({ count: 0 })
      return json({})
    })

  it('goes back to the saved theme and warns when the save fails', async () => {
    failingPut()
    const errorToast = vi.spyOn(toast, 'error')
    renderWithProviders(
      <Routes>
        <Route element={<Layout />}>
          <Route path="/ativos" element={<p>Ativos</p>} />
        </Route>
      </Routes>,
      createTestQueryClient(admin, 'light'),
      '/ativos',
    )

    await userEvent.click(darkButton())

    await waitFor(() => expect(errorToast).toHaveBeenCalledWith('Não foi possível salvar o tema.'))
    expect(isDark()).toBe(false)
    expect(lightButton()).toHaveAttribute('aria-pressed', 'true')
  })

  it('goes back to the system theme when nothing was ever saved', async () => {
    failingPut()
    setSystemDark(true)
    initTheme()
    renderLayout()

    await userEvent.click(lightButton())

    await waitFor(() => expect(isDark()).toBe(true))
    expect(darkButton()).toHaveAttribute('aria-pressed', 'true')
  })

  it('saves quick clicks one after the other and keeps the last choice', async () => {
    let failFirst: (() => void) | undefined
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = String(input)
      if (url === '/api/me/preferences' && init?.method === 'PUT') {
        const body = JSON.parse(String(init.body)) as { theme: string }
        if (!failFirst) {
          return new Promise<Response>((resolve) => {
            failFirst = () => resolve(new Response(JSON.stringify({ title: 'Banco indisponível' }), { status: 503 }))
          })
        }
        return json(body)
      }
      if (url === '/api/alerts/unread-count') return json({ count: 0 })
      return json({})
    })
    const errorToast = vi.spyOn(toast, 'error')
    renderLayout()

    await userEvent.click(darkButton())
    await userEvent.click(lightButton())
    await userEvent.click(darkButton())
    expect(isDark()).toBe(true)
    await waitFor(() => expect(preferencePuts(fetchSpy)).toEqual([{ theme: 'dark' }]))

    act(() => failFirst?.())

    await waitFor(() => expect(preferencePuts(fetchSpy)).toEqual([{ theme: 'dark' }, { theme: 'light' }, { theme: 'dark' }]))
    await waitFor(() => expect(isDark()).toBe(true))
    expect(darkButton()).toHaveAttribute('aria-pressed', 'true')
    expect(errorToast).not.toHaveBeenCalled()
  })
})
