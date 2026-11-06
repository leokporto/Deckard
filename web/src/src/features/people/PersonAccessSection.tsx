import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { CloseAccessDialog, GrantAccessDialog, type CloseAccessMode } from '@/features/systems/AccessDialogs'
import { usePersonAccesses, type AccessGrant } from '@/features/systems/api'
import { accessEndReasonLabels, formatDate } from '@/lib/format'

function SystemLink({ grant }: { grant: AccessGrant }) {
  return (
    <Link className="font-medium underline" to={`/sistemas/${grant.system.id}`}>
      {grant.system.name}
    </Link>
  )
}

interface PersonAccessSectionProps {
  personId: number
  /** An offboarded person receives no accesses (FR-030); the API refuses it anyway. */
  canGrant?: boolean
}

/** Systems the person has an account on, past accesses and, apart, the corrections (FR-006, FR-008). */
export function PersonAccessSection({ personId, canGrant = true }: PersonAccessSectionProps) {
  const accesses = usePersonAccesses(personId)
  const [granting, setGranting] = useState(false)
  const [closing, setClosing] = useState<{ grant: AccessGrant; mode: CloseAccessMode } | null>(null)

  if (accesses.isPending) return <p className="text-muted-foreground text-sm">Carregando acessos…</p>
  if (accesses.isError) return <p className="text-sm">Não foi possível carregar os acessos.</p>

  const open = accesses.data.filter((g) => g.endDate === null)
  const past = accesses.data.filter((g) => g.endDate !== null && g.endReason !== 'correction')
  const corrections = accesses.data.filter((g) => g.endReason === 'correction')

  return (
    <Card>
      <CardHeader className="flex flex-row items-center justify-between">
        <CardTitle className="text-base">Acessos a sistemas</CardTitle>
        {canGrant && (
          <RequireAdmin>
            <Button size="sm" variant="outline" onClick={() => setGranting(true)}>
              Conceder acesso
            </Button>
          </RequireAdmin>
        )}
      </CardHeader>
      <CardContent className="space-y-4 text-sm">
        <div>
          <p className="font-medium">Acessos</p>
          {open.length === 0 ? (
            <p className="text-muted-foreground">Nenhum acesso aberto.</p>
          ) : (
            <ul className="space-y-1">
              {open.map((g) => (
                <li key={g.id} className="flex flex-wrap items-center gap-2">
                  <SystemLink grant={g} />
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
        </div>

        {past.length > 0 && (
          <div>
            <p className="font-medium">Acessos passados</p>
            <ul className="list-disc pl-5" aria-label="Acessos passados">
              {past.map((g) => (
                <li key={g.id}>
                  <SystemLink grant={g} /> · {g.account} — de {formatDate(g.startDate)} a {g.endDate ? formatDate(g.endDate) : '—'}
                  {g.endReason && <span className="text-muted-foreground"> — {accessEndReasonLabels[g.endReason]}</span>}
                </li>
              ))}
            </ul>
          </div>
        )}

        {corrections.length > 0 && (
          <div>
            <p className="font-medium">Correções</p>
            <p className="text-muted-foreground">Lançamentos corrigidos; não contam como uso.</p>
            <ul className="list-disc pl-5" aria-label="Correções">
              {corrections.map((g) => (
                <li key={g.id}>
                  <SystemLink grant={g} /> · {g.account}
                  {g.note && <span className="text-muted-foreground"> — {g.note}</span>}
                </li>
              ))}
            </ul>
          </div>
        )}
      </CardContent>

      <GrantAccessDialog open={granting} onClose={() => setGranting(false)} personId={personId} />
      <CloseAccessDialog grant={closing?.grant ?? null} mode={closing?.mode ?? 'revoke'} onClose={() => setClosing(null)} />
    </Card>
  )
}
