import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { ApiError } from '@/lib/api'
import { formatDate, formatDateTime } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { useSetSystemActive, useSystem, type AccessGrant } from './api'
import { CloseAccessDialog, GrantAccessDialog, type CloseAccessMode } from './AccessDialogs'
import { SystemFormDialog } from './SystemForm'

/** The open accesses a refused deactivation lists (FR-002). */
function blockingGrants(error: unknown): AccessGrant[] | null {
  if (!(error instanceof ApiError) || error.status !== 409) return null
  const openGrants = error.problem.openGrants
  return Array.isArray(openGrants) ? (openGrants as AccessGrant[]) : null
}

export function SystemDetailPage() {
  const id = Number(useParams().id)
  const system = useSystem(id)
  const setActive = useSetSystemActive(id)
  const [editing, setEditing] = useState(false)
  const [granting, setGranting] = useState(false)
  const [closing, setClosing] = useState<{ grant: AccessGrant; mode: CloseAccessMode } | null>(null)
  const [blocking, setBlocking] = useState<AccessGrant[] | null>(null)

  if (system.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (system.isError) return <p className="text-sm">Sistema não encontrado.</p>

  const s = system.data

  async function toggleActive() {
    setBlocking(null)
    try {
      await setActive.mutateAsync(!s.isActive)
      toast.success(s.isActive ? 'Sistema desativado.' : 'Sistema reativado.')
    } catch (error) {
      const grants = blockingGrants(error)
      if (grants) setBlocking(grants)
      else showApiError(error)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">{s.name}</h1>
        <RequireAdmin>
          <Button variant="outline" onClick={() => setEditing(true)}>
            Editar
          </Button>
        </RequireAdmin>
        <RequireAdmin>
          <Button variant="outline" onClick={toggleActive} disabled={setActive.isPending}>
            {s.isActive ? 'Desativar' : 'Reativar'}
          </Button>
        </RequireAdmin>
      </div>

      {blocking && (
        <Card role="alert" className="border-destructive">
          <CardHeader>
            <CardTitle className="text-base">Revogue estes acessos antes de desativar</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="list-disc pl-5 text-sm">
              {blocking.map((g) => (
                <li key={g.id}>
                  {g.person.displayName} · {g.account}
                </li>
              ))}
            </ul>
          </CardContent>
        </Card>
      )}

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            Dados <Badge variant="outline">{s.isActive ? 'Ativo' : 'Desativado'}</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-muted-foreground">Descrição</dt>
            <dd>{s.description ?? '—'}</dd>
            <dt className="text-muted-foreground">Observações</dt>
            <dd className="whitespace-pre-line">{s.notes ?? '—'}</dd>
            <dt className="text-muted-foreground">Atualizado em</dt>
            <dd>{formatDateTime(s.updatedAt)}</dd>
          </dl>
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="flex flex-row items-center justify-between">
          <CardTitle className="text-base">Quem tem acesso ({s.openGrantCount})</CardTitle>
          {s.isActive && (
            <RequireAdmin>
              <Button size="sm" variant="outline" onClick={() => setGranting(true)}>
                Conceder acesso
              </Button>
            </RequireAdmin>
          )}
        </CardHeader>
        <CardContent className="text-sm">
          {s.openGrants.length === 0 ? (
            <p className="text-muted-foreground">Nenhum acesso aberto.</p>
          ) : (
            <ul className="space-y-2">
              {s.openGrants.map((g) => (
                <li key={g.id} className="flex flex-wrap items-center gap-2">
                  <Link className="font-medium underline" to={`/pessoas/${g.person.id}`}>
                    {g.person.displayName}
                  </Link>
                  <span>· {g.account}</span>
                  <span className="text-muted-foreground mr-auto">desde {formatDate(g.startDate)}</span>
                  <RequireAdmin>
                    <Button size="sm" variant="ghost" onClick={() => setClosing({ grant: g, mode: 'revoke' })}>
                      Revogar
                    </Button>
                  </RequireAdmin>
                  <RequireAdmin>
                    <Button size="sm" variant="ghost" onClick={() => setClosing({ grant: g, mode: 'correct' })}>
                      Corrigir
                    </Button>
                  </RequireAdmin>
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>

      <SystemFormDialog open={editing} onOpenChange={setEditing} system={s} />
      <GrantAccessDialog open={granting} onClose={() => setGranting(false)} systemId={s.id} />
      <CloseAccessDialog grant={closing?.grant ?? null} mode={closing?.mode ?? 'revoke'} onClose={() => setClosing(null)} />
    </div>
  )
}
