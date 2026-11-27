import type { ReactNode } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { TooltipProvider } from '@/components/ui/tooltip'
import { meQueryKey, type Me } from '@/features/access/useMe'
import { preferenceKeys, type PreferenceResponse } from '@/features/theme/api'
import type { Theme } from '@/lib/theme'

/**
 * `theme` seeds the user's saved theme (feature 006); by default none, so the Layout does not wait for
 * /api/me/preferences. Pass `seedTheme = false` to leave the preference unloaded.
 */
export function createTestQueryClient(me?: Me, theme: Theme | null = null, seedTheme = true): QueryClient {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  if (me) client.setQueryData(meQueryKey, me)
  if (seedTheme) client.setQueryData<PreferenceResponse>(preferenceKeys.me, { theme })
  return client
}

/** `path` is the initial location, for pages that read route parameters. */
export function renderWithProviders(ui: ReactNode, client: QueryClient = createTestQueryClient(), path = '/') {
  return {
    client,
    ...render(
      <QueryClientProvider client={client}>
        <TooltipProvider>
          <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
        </TooltipProvider>
      </QueryClientProvider>,
    ),
  }
}

export const admin: Me = { name: 'Admin', username: 'admin@spin', roles: ['Admin'] }
export const viewer: Me = { name: 'Leitor', username: 'leitor@spin', roles: ['Viewer'] }
