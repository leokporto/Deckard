import { useLayoutEffect, useRef } from 'react'
import { NavLink, Navigate, Outlet } from 'react-router-dom'
import { useIsFetching, useQueryClient } from '@tanstack/react-query'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Toaster } from '@/components/ui/sonner'
import { TooltipProvider } from '@/components/ui/tooltip'
import { ApiError } from '@/lib/api'
import { cn } from '@/lib/utils'
import { useMe } from '@/features/access/useMe'
import { UnreadBadge } from '@/features/alerts/UnreadBadge'
import { usePreferences } from '@/features/theme/api'
import { ThemeToggle } from '@/features/theme/ThemeToggle'
import { setChoice, useActiveTheme, type Theme } from '@/lib/theme'

function navClass({ isActive }: { isActive: boolean }) {
  return cn('rounded-md px-3 py-2 text-sm font-medium', isActive ? 'bg-muted' : 'text-muted-foreground hover:text-foreground')
}

export function Layout() {
  const me = useMe()
  const theme = useActiveTheme()
  // Alerts and their unread count exist only for Admins (FR-022, FR-024).
  const isAdmin = me.data?.roles.includes('Admin') ?? false
  const hasRole = (me.data?.roles.length ?? 0) > 0
  const preferences = usePreferences(hasRole)
  const themeReady = useSavedTheme(preferences.isPending, preferences.data?.theme ?? null)

  if (me.isPending) return <Entering />
  if (me.isError) return <ErrorPage error={me.error} />
  if (!hasRole) return <Navigate to="/sem-acesso" replace />
  // No content before the saved theme is applied (FR-012); a failed read keeps the system theme (FR-020).
  if (!themeReady) return <Entering />

  return (
    <TooltipProvider>
      <header className="border-b">
        <div className="mx-auto flex max-w-6xl items-center gap-6 px-4 py-3">
          <img alt="Deckard" className="h-6 w-auto" src={theme === 'dark' ? '/deckardb.png' : '/deckardw.png'} />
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
          <div className="ml-auto flex items-center gap-3">
            <ThemeToggle />
            <span className="text-muted-foreground text-sm">{me.data.name}</span>
          </div>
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

function Entering() {
  return <p className="text-muted-foreground p-6 text-sm">Entrando…</p>
}

/**
 * Applies the saved theme once, when the preference first settles, and reports when the content may be drawn
 * (research R6). Runs in a layout effect, so the theme is set before the browser paints (React re-renders the
 * subscribers synchronously) and no subscriber is notified during a render. Later changes come from the theme
 * buttons, so the saved value is never re-applied over them.
 */
function useSavedTheme(pending: boolean, saved: Theme | null): boolean {
  const applied = useRef(false)
  useLayoutEffect(() => {
    if (applied.current || pending) return
    applied.current = true
    if (saved !== null) setChoice(saved)
  }, [pending, saved])
  return !pending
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
