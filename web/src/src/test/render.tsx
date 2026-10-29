import type { ReactNode } from 'react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { TooltipProvider } from '@/components/ui/tooltip'
import { meQueryKey, type Me } from '@/features/access/useMe'

export function createTestQueryClient(me?: Me): QueryClient {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } })
  if (me) client.setQueryData(meQueryKey, me)
  return client
}

export function renderWithProviders(ui: ReactNode, client: QueryClient = createTestQueryClient()) {
  return {
    client,
    ...render(
      <QueryClientProvider client={client}>
        <TooltipProvider>
          <MemoryRouter>{ui}</MemoryRouter>
        </TooltipProvider>
      </QueryClientProvider>,
    ),
  }
}

export const admin: Me = { name: 'Admin', username: 'admin@spin', roles: ['Admin'] }
export const viewer: Me = { name: 'Leitor', username: 'leitor@spin', roles: ['Viewer'] }
