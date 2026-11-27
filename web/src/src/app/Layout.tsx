import { NavLink, Navigate, Outlet } from 'react-router-dom'
import { useIsFetching, useQueryClient } from '@tanstack/react-query'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Toaster } from '@/components/ui/sonner'
import { TooltipProvider } from '@/components/ui/tooltip'
import { ApiError } from '@/lib/api'
import { cn } from '@/lib/utils'
import { useMe } from '@/features/access/useMe'
import { UnreadBadge } from '@/features/alerts/UnreadBadge'

function navClass({ isActive }: { isActive: boolean }) {
  return cn('rounded-md px-3 py-2 text-sm font-medium', isActive ? 'bg-muted' : 'text-muted-foreground hover:text-foreground')
}

export function Layout() {
  const me = useMe()
  // Alerts and their unread count exist only for Admins (FR-022, FR-024).
  const isAdmin = me.data?.roles.includes('Admin') ?? false

  if (me.isPending) return <p className="text-muted-foreground p-6 text-sm">Entrando…</p>
  if (me.isError) return <ErrorPage error={me.error} />
  if (me.data.roles.length === 0) return <Navigate to="/sem-acesso" replace />

  return (
    <TooltipProvider>
      <header className="border-b">
        <div className="mx-auto flex max-w-6xl items-center gap-6 px-4 py-3">
          <span className="text-lg font-semibold">Deckard</span>
          <nav className="flex gap-1">
            <NavLink to="/ativos" className={navClass}>
              Ativos
            </NavLink>
            <NavLink to="/pessoas" className={navClass}>
              Pessoas
            </NavLink>
            <NavLink to="/licencas" className={navClass}>
              Licenças
            </NavLink>
            <NavLink to="/sistemas" className={navClass}>
              Sistemas
            </NavLink>
            {isAdmin && (
              <NavLink to="/avisos" className={navClass}>
                Avisos
                <UnreadBadge />
              </NavLink>
            )}
          </nav>
          <span className="text-muted-foreground ml-auto text-sm">{me.data.name}</span>
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">
        <UnavailableNotice />
        <Outlet />
      </main>
      <Toaster />
    </TooltipProvider>
  )
}

/** FR-003 (002): a 503 from any query shows the API's explanation instead of a blank screen. */
function UnavailableNotice() {
  const queryClient = useQueryClient()
  // Re-render when queries settle so the latest errors are read.
  useIsFetching()
  const unavailable = queryClient
    .getQueryCache()
    .getAll()
    .map((query) => query.state.error)
    .find((error): error is ApiError => error instanceof ApiError && error.status === 503)

  if (!unavailable) return null
  return (
    <Alert variant="destructive" className="mb-4">
      <AlertTitle>{unavailable.title}</AlertTitle>
      <AlertDescription>{unavailable.detail}</AlertDescription>
    </Alert>
  )
}

function ErrorPage({ error }: { error: Error }) {
  return (
    <div className="mx-auto mt-24 max-w-lg px-4">
      <Alert variant="destructive">
        <AlertTitle>Não foi possível carregar o Deckard</AlertTitle>
        <AlertDescription>{error instanceof ApiError ? error.detail ?? error.title : error.message}</AlertDescription>
      </Alert>
    </div>
  )
}
