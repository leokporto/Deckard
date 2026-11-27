import { useState } from 'react'
import { Navigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useIsAdmin } from '@/features/access/useMe'
import { SyncButton } from '@/features/people/SyncButton'
import { alertRuleLabels, alertSeverityLabels, formatDateTime, type AlertRule, type AlertSeverity } from '@/lib/format'
import { selectClassName, showApiError } from '@/lib/forms'
import { syncSummary, triggeredByLabel, useAlerts, useMarkAllRead, useSyncRuns, type AlertFilter } from './api'
import { AlertCard } from './AlertCard'

type ReadFilter = 'all' | 'unread'

function AlertList({ filter, empty }: { filter: AlertFilter; empty: string }) {
  const alerts = useAlerts(filter)
  if (alerts.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (alerts.isError) return <p className="text-sm">Não foi possível carregar os avisos.</p>
  if (alerts.data.length === 0) return <p className="text-muted-foreground text-sm">{empty}</p>

  return (
    <div className="space-y-2">
      {alerts.data.map((alert) => (
        <AlertCard key={alert.id} alert={alert} />
      ))}
    </div>
  )
}

function OpenAlerts() {
  const [severity, setSeverity] = useState<AlertSeverity | 'all'>('all')
  const [rule, setRule] = useState<AlertRule | 'all'>('all')
  const [read, setRead] = useState<ReadFilter>('all')
  const markAll = useMarkAllRead()

  const filter: AlertFilter = {
    status: 'open',
    ...(severity !== 'all' && { severity }),
    ...(rule !== 'all' && { rule }),
    ...(read === 'unread' && { read: false }),
  }

  async function readAll() {
    try {
      const result = await markAll.mutateAsync()
      toast.success(result.marked === 0 ? 'Nenhum aviso para marcar.' : `${result.marked} avisos marcados como lidos.`)
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center gap-3">
        <select
          aria-label="Gravidade"
          className={selectClassName}
          value={severity}
          onChange={(e) => setSeverity(e.target.value as AlertSeverity | 'all')}
        >
          <option value="all">Todas as gravidades</option>
          {(Object.keys(alertSeverityLabels) as AlertSeverity[]).map((s) => (
            <option key={s} value={s}>
              {alertSeverityLabels[s]}
            </option>
          ))}
        </select>
        <select aria-label="Regra" className={selectClassName} value={rule} onChange={(e) => setRule(e.target.value as AlertRule | 'all')}>
          <option value="all">Todas as regras</option>
          {(Object.keys(alertRuleLabels) as AlertRule[]).map((r) => (
            <option key={r} value={r}>
              {alertRuleLabels[r]}
            </option>
          ))}
        </select>
        <select aria-label="Leitura" className={selectClassName} value={read} onChange={(e) => setRead(e.target.value as ReadFilter)}>
          <option value="all">Lidos e não lidos</option>
          <option value="unread">Só não lidos</option>
        </select>
        <Button variant="outline" className="ml-auto" onClick={readAll} disabled={markAll.isPending}>
          Marcar todos como lidos
        </Button>
      </div>
      <AlertList filter={filter} empty="Nenhum aviso aberto." />
    </div>
  )
}

/** History of the daily routine: its record is the sync run (FR-006). */
function SyncRuns() {
  const runs = useSyncRuns()
  if (runs.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (runs.isError) return <p className="text-sm">Não foi possível carregar as execuções.</p>
  if (runs.data.length === 0) return <p className="text-muted-foreground text-sm">Nenhuma execução registrada.</p>

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Início</TableHead>
          <TableHead>Origem</TableHead>
          <TableHead>Situação</TableHead>
          <TableHead>Resumo</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {runs.data.map((run) => (
          <TableRow key={run.id}>
            <TableCell>{formatDateTime(run.startedAt)}</TableCell>
            <TableCell>{triggeredByLabel(run.triggeredBy)}</TableCell>
            <TableCell>{run.status === 'succeeded' ? 'Sucesso' : 'Falha'}</TableCell>
            <TableCell className="whitespace-normal">{run.status === 'succeeded' ? syncSummary(run) : run.errorMessage}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}

/** Risk alerts, Admin only (FR-022, FR-025). */
export function AlertsPage() {
  const isAdmin = useIsAdmin()
  if (!isAdmin) return <Navigate to="/ativos" replace />

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">Avisos</h1>
        <SyncButton />
      </div>
      <Tabs defaultValue="open">
        <TabsList>
          <TabsTrigger value="open">Abertos</TabsTrigger>
          <TabsTrigger value="closed">Histórico</TabsTrigger>
          <TabsTrigger value="runs">Execuções</TabsTrigger>
        </TabsList>
        <TabsContent value="open">
          <OpenAlerts />
        </TabsContent>
        <TabsContent value="closed">
          <AlertList filter={{ status: 'closed' }} empty="Nenhum aviso encerrado." />
        </TabsContent>
        <TabsContent value="runs">
          <SyncRuns />
        </TabsContent>
      </Tabs>
    </div>
  )
}
