import { useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { ConfirmDialog } from '@/components/ConfirmDialog'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { usePerson } from '@/features/people/api'
import {
  formatDate,
  formatDateTime,
  offboardingStatusLabels,
  offboardingTaskKindLabels,
  offboardingTaskStatusLabels,
} from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { toast } from 'sonner'
import {
  useCancelOffboarding,
  useOffboarding,
  useRefreshChecklist,
  useReopenTask,
  useResolveTask,
  type OffboardingDetail,
  type OffboardingTask,
} from './api'
import { CompleteDialog } from './CompleteDialog'
import { NotApplicableDialog } from './ResolveTaskDialog'

export const manualSeatWarning = 'A quantidade da licença será reduzida em 1 no "Desligar"; não a edite antes.'

function DueDate({ task }: { task: OffboardingTask }) {
  if (task.kind !== 'reduce_seat') return <>—</>
  return <>{task.dueDate ? `até ${formatDate(task.dueDate)}` : 'sem data de cobrança'}</>
}

function TaskRow({ task, editable, onNotApplicable }: { task: OffboardingTask; editable: boolean; onNotApplicable: () => void }) {
  const resolve = useResolveTask()
  const reopen = useReopenTask()
  const busy = resolve.isPending || reopen.isPending

  async function markDone() {
    try {
      await resolve.mutateAsync({ taskId: task.id, status: 'done', justification: null })
    } catch (error) {
      showApiError(error)
    }
  }

  async function reopenTask() {
    try {
      await reopen.mutateAsync(task.id)
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <TableRow>
      <TableCell>{offboardingTaskKindLabels[task.kind]}</TableCell>
      <TableCell>
        <div>{task.item.label}</div>
        {!task.item.isOpen && <div className="text-muted-foreground text-xs">Item já encerrado</div>}
        {task.kind === 'reduce_seat' && task.item.licenseSource === 'manual' && (
          <div className="text-xs text-amber-700 dark:text-amber-400">{manualSeatWarning}</div>
        )}
      </TableCell>
      <TableCell>
        <DueDate task={task} />
      </TableCell>
      <TableCell>
        <Badge variant={task.status === 'pending' ? 'outline' : 'secondary'}>{offboardingTaskStatusLabels[task.status]}</Badge>
        {task.justification && <div className="text-muted-foreground mt-1 text-xs">{task.justification}</div>}
      </TableCell>
      <TableCell className="text-xs">
        {task.resolvedBy ? (
          <>
            {task.resolvedBy}
            <div className="text-muted-foreground">{task.resolvedAt ? formatDateTime(task.resolvedAt) : ''}</div>
          </>
        ) : (
          '—'
        )}
      </TableCell>
      {editable && (
        <TableCell className="space-x-1 whitespace-nowrap text-right">
          {task.status === 'pending' ? (
            <>
              <RequireAdmin>
                <Button size="sm" variant="outline" onClick={markDone} disabled={busy}>
                  Executada
                </Button>
              </RequireAdmin>
              <RequireAdmin>
                <Button size="sm" variant="ghost" onClick={onNotApplicable} disabled={busy}>
                  Não se aplica
                </Button>
              </RequireAdmin>
            </>
          ) : (
            <RequireAdmin>
              <Button size="sm" variant="ghost" onClick={reopenTask} disabled={busy}>
                Reabrir
              </Button>
            </RequireAdmin>
          )}
        </TableCell>
      )}
    </TableRow>
  )
}

/** The checklist of one offboarding: open ones accept changes, closed ones are history (FR-016, FR-026). */
export function Checklist({ offboarding }: { offboarding: OffboardingDetail }) {
  const [notApplicable, setNotApplicable] = useState<OffboardingTask | null>(null)
  const editable = offboarding.status === 'open'

  return (
    <>
      {offboarding.tasks.length === 0 ? (
        <p className="text-muted-foreground text-sm">Nada concedido a esta pessoa: o checklist está vazio.</p>
      ) : (
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Tarefa</TableHead>
              <TableHead>Item</TableHead>
              <TableHead>Prazo</TableHead>
              <TableHead>Situação</TableHead>
              <TableHead>Resolvida por</TableHead>
              {editable && <TableHead />}
            </TableRow>
          </TableHeader>
          <TableBody>
            {offboarding.tasks.map((task) => (
              <TaskRow key={task.id} task={task} editable={editable} onNotApplicable={() => setNotApplicable(task)} />
            ))}
          </TableBody>
        </Table>
      )}
      <NotApplicableDialog task={notApplicable} onClose={() => setNotApplicable(null)} />
    </>
  )
}

export function OffboardingHeader({ offboarding }: { offboarding: OffboardingDetail }) {
  return (
    <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-1 text-sm">
      <dt className="text-muted-foreground">Situação</dt>
      <dd>{offboardingStatusLabels[offboarding.status]}</dd>
      <dt className="text-muted-foreground">Andamento</dt>
      <dd aria-label="Andamento">
        {offboarding.resolvedCount} / {offboarding.taskCount}
      </dd>
      <dt className="text-muted-foreground">Aberto por</dt>
      <dd>
        {offboarding.openedBy} em {formatDateTime(offboarding.openedAt)}
      </dd>
      <dt className="text-muted-foreground">Checklist gerado em</dt>
      <dd>{formatDateTime(offboarding.checklistGeneratedAt)}</dd>
      {offboarding.effectiveDate && (
        <>
          <dt className="text-muted-foreground">Data efetiva</dt>
          <dd>{formatDate(offboarding.effectiveDate)}</dd>
        </>
      )}
      {offboarding.closedBy && (
        <>
          <dt className="text-muted-foreground">{offboarding.status === 'cancelled' ? 'Cancelado por' : 'Concluído por'}</dt>
          <dd>
            {offboarding.closedBy} em {offboarding.closedAt ? formatDateTime(offboarding.closedAt) : ''}
          </dd>
        </>
      )}
    </dl>
  )
}

/** "Desligar" stays unavailable until every task is resolved and no item lacks a task (FR-018). */
function OpenOffboardingActions({ offboarding }: { offboarding: OffboardingDetail }) {
  const navigate = useNavigate()
  const refresh = useRefreshChecklist()
  const cancel = useCancelOffboarding()
  const [completing, setCompleting] = useState(false)
  const [cancelling, setCancelling] = useState(false)

  async function cancelOffboarding() {
    try {
      await cancel.mutateAsync(offboarding.id)
      toast.success('Desligamento cancelado.')
      setCancelling(false)
      navigate(`/pessoas/${offboarding.person.id}`)
    } catch (error) {
      showApiError(error)
    }
  }

  async function refreshChecklist() {
    try {
      const refreshed = await refresh.mutateAsync(offboarding.id)
      const added = refreshed.taskCount - offboarding.taskCount
      toast.success(added > 0 ? `Checklist atualizado: ${added} tarefa(s) nova(s).` : 'Checklist atualizado: nada novo.')
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <>
      <RequireAdmin>
        <Button variant="outline" onClick={refreshChecklist} disabled={refresh.isPending}>
          Atualizar checklist
        </Button>
      </RequireAdmin>
      <RequireAdmin>
        <Button variant="destructive" onClick={() => setCompleting(true)} disabled={!offboarding.canComplete}>
          Desligar
        </Button>
      </RequireAdmin>
      <RequireAdmin>
        <Button variant="ghost" onClick={() => setCancelling(true)}>
          Cancelar desligamento
        </Button>
      </RequireAdmin>
      <CompleteDialog offboarding={offboarding} open={completing} onClose={() => setCompleting(false)} />
      <ConfirmDialog
        open={cancelling}
        title="Cancelar desligamento"
        confirmLabel="Cancelar desligamento"
        pending={cancel.isPending}
        onConfirm={cancelOffboarding}
        onClose={() => setCancelling(false)}
      >
        Nenhum ativo, licença ou acesso é alterado. O checklist fica no histórico da pessoa.
      </ConfirmDialog>
    </>
  )
}

/** /pessoas/:id/desligamento shows the open offboarding of the person; ?id= shows a past one, read only. */
export function OffboardingPage() {
  const personId = Number(useParams().id)
  const [search] = useSearchParams()
  const person = usePerson(personId)
  const requested = search.get('id')
  const offboardingId = requested ? Number(requested) : (person.data?.openOffboardingId ?? null)
  const offboarding = useOffboarding(offboardingId)

  if (person.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (person.isError) return <p className="text-sm">Pessoa não encontrada.</p>
  if (offboardingId === null) {
    return (
      <p className="text-sm">
        {person.data.displayName} não tem desligamento aberto.{' '}
        <Link className="underline" to={`/pessoas/${personId}`}>
          Voltar para a pessoa
        </Link>
      </p>
    )
  }
  if (offboarding.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (offboarding.isError) return <p className="text-sm">Desligamento não encontrado.</p>

  const o = offboarding.data

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">
          Desligamento —{' '}
          <Link className="underline" to={`/pessoas/${o.person.id}`}>
            {o.person.displayName}
          </Link>
        </h1>
        {o.status === 'open' && <OpenOffboardingActions offboarding={o} />}
      </div>

      <Card>
        <CardHeader>
          <CardTitle className="text-base">Resumo</CardTitle>
        </CardHeader>
        <CardContent>
          <OffboardingHeader offboarding={o} />
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle className="text-base">Checklist</CardTitle>
        </CardHeader>
        <CardContent>
          <Checklist offboarding={o} />
        </CardContent>
      </Card>
    </div>
  )
}
