import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/ConfirmDialog'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { EntityAlerts } from '@/features/alerts/EntityAlerts'
import { useOpenOffboarding, useReinstatePerson } from '@/features/offboarding/api'
import { formatDate, formatDateTime, personSourceLabels } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { personSituation, usePerson, useSetPersonActive } from './api'
import { PersonAccessSection } from './PersonAccessSection'
import { PersonAssetsSection } from './PersonAssetsSection'
import { PersonLicensesSection } from './PersonLicensesSection'
import { PersonOffboardingsSection } from './PersonOffboardingsSection'
import { PersonFormDialog } from './PersonForm'

export function PersonDetailPage() {
  const id = Number(useParams().id)
  const navigate = useNavigate()
  const person = usePerson(id)
  const setActive = useSetPersonActive(id)
  const openOffboarding = useOpenOffboarding()
  const reinstate = useReinstatePerson()
  const [editing, setEditing] = useState(false)
  const [reinstating, setReinstating] = useState(false)
  const [starting, setStarting] = useState(false)

  if (person.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (person.isError) return <p className="text-sm">Pessoa não encontrada.</p>

  const p = person.data

  async function toggleActive() {
    try {
      await setActive.mutateAsync(!p.isActive)
      toast.success(p.isActive ? 'Terceirizado desativado.' : 'Terceirizado reativado.')
    } catch (error) {
      showApiError(error)
    }
  }

  async function reinstatePerson() {
    try {
      await reinstate.mutateAsync(p.id)
      toast.success('Pessoa reativada no Deckard.')
      setReinstating(false)
    } catch (error) {
      showApiError(error)
    }
  }

  // "Iniciar desligamento" opens the offboarding and generates the checklist; nothing is revoked (FR-009, FR-011).
  async function startOffboarding() {
    try {
      await openOffboarding.mutateAsync(p.id)
      setStarting(false)
      navigate(`/pessoas/${p.id}/desligamento`)
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">{p.displayName}</h1>
        {/* "Ver tarefas" only shows the open offboarding, to any reader; it never opens one (FR-009). */}
        {p.hasOpenOffboarding ? (
          <Button variant="outline" asChild>
            <Link to={`/pessoas/${p.id}/desligamento`}>Ver tarefas</Link>
          </Button>
        ) : p.offboardedOn === null ? (
          <RequireAdmin>
            <Button variant="outline" onClick={() => setStarting(true)}>
              Iniciar desligamento
            </Button>
          </RequireAdmin>
        ) : (
          // An offboarded person is reinstated before a new offboarding is started (FR-009, FR-027).
          <RequireAdmin>
            <Button variant="outline" onClick={() => setReinstating(true)}>
              Reativar no Deckard
            </Button>
          </RequireAdmin>
        )}
        <RequireAdmin>
          <Button variant="outline" onClick={() => setEditing(true)}>
            Editar
          </Button>
        </RequireAdmin>
        {p.source === 'manual' && (
          <RequireAdmin>
            <Button variant="outline" onClick={toggleActive} disabled={setActive.isPending}>
              {p.isActive ? 'Desativar' : 'Reativar'}
            </Button>
          </RequireAdmin>
        )}
      </div>

      <EntityAlerts personId={p.id} />

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            Dados <Badge variant="secondary">{personSourceLabels[p.source]}</Badge>
            <Badge variant="outline">{personSituation(p)}</Badge>
            {p.offboardedOn && <Badge variant="destructive">Desligada em {formatDate(p.offboardedOn)}</Badge>}
            {p.hasOpenOffboarding && <Badge variant="secondary">Desligamento aberto</Badge>}
          </CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-muted-foreground">E-mail</dt>
            <dd>{p.email ?? '—'}</dd>
            <dt className="text-muted-foreground">Cargo</dt>
            <dd>{p.jobTitle ?? '—'}</dd>
            <dt className="text-muted-foreground">Departamento</dt>
            <dd>{p.department ?? '—'}</dd>
            <dt className="text-muted-foreground">Telefone</dt>
            <dd>{p.phone ?? '—'}</dd>
            <dt className="text-muted-foreground">Observações</dt>
            <dd className="whitespace-pre-line">{p.notes ?? '—'}</dd>
            <dt className="text-muted-foreground">Atualizado em</dt>
            <dd>{formatDateTime(p.updatedAt)}</dd>
          </dl>
        </CardContent>
      </Card>

      <PersonAssetsSection personId={p.id} />

      <PersonLicensesSection personId={p.id} />

      <PersonAccessSection personId={p.id} canGrant={p.offboardedOn === null} />

      <PersonOffboardingsSection personId={p.id} />

      <ConfirmDialog
        open={starting}
        title="Iniciar desligamento"
        confirmLabel="Iniciar desligamento"
        pending={openOffboarding.isPending}
        onConfirm={startOffboarding}
        onClose={() => setStarting(false)}
      >
        Abre o desligamento e gera o checklist com tudo o que está concedido à pessoa. Nada é revogado agora: os vínculos
        só são encerrados em &quot;Desligar&quot;.
      </ConfirmDialog>

      <ConfirmDialog
        open={reinstating}
        title="Reativar no Deckard"
        confirmLabel="Reativar"
        pending={reinstate.isPending}
        onConfirm={reinstatePerson}
        onClose={() => setReinstating(false)}
      >
        A pessoa volta a poder receber ativos, licenças e acessos. Nenhum vínculo encerrado no desligamento é reaberto.
      </ConfirmDialog>

      <PersonFormDialog open={editing} onOpenChange={setEditing} person={p} />
    </div>
  )
}
