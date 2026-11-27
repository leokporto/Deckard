import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Loader2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import {
  alertKeys,
  syncKeys,
  syncSummary,
  triggeredByLabel,
  useLastSync,
  type RoutineAccepted,
  type RoutineStatus,
  type SyncRun,
} from '@/features/alerts/api'
import { licenseKeys } from '@/features/licenses/api'
import { apiFetch } from '@/lib/api'
import { formatDateTime } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { personKeys } from './api'

const pollLimitMs = 2 * 60_000

const sleep = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))

/**
 * Runs the daily routine (sync, then the risk evaluation) and follows it until the evaluation is done
 * (research R9). `pollMs` is only shortened by tests.
 */
export function SyncButton({ pollMs = 2000 }: { pollMs?: number }) {
  const queryClient = useQueryClient()
  const last = useLastSync()
  const [running, setRunning] = useState(false)

  async function waitForRoutine(): Promise<boolean> {
    for (let waited = 0; waited < pollLimitMs; waited += pollMs) {
      await sleep(pollMs)
      const status = await apiFetch<RoutineStatus>('/api/routine/status')
      if (!status.running) return true
    }
    return false
  }

  async function run() {
    setRunning(true)
    try {
      const accepted = await apiFetch<RoutineAccepted>('/api/routine/run', { method: 'POST' })
      toast.info('Rotina iniciada.')

      if (!(await waitForRoutine())) {
        toast.warning('A rotina ainda está em andamento; os avisos aparecem quando ela terminar.')
        return
      }

      const { run: lastRun } = await apiFetch<{ run: SyncRun | null }>('/api/sync/entra/last')
      queryClient.setQueryData(syncKeys.last, { run: lastRun })
      // Compared with the server's acceptedAt, never with the browser clock; Date.parse keeps both at
      // millisecond precision, as the database stores the run.
      if (lastRun === null || Date.parse(lastRun.startedAt) < Date.parse(accepted.acceptedAt)) {
        toast.info('Avisos atualizados; a sincronização não rodou porque outra estava em andamento.')
      } else if (lastRun.status === 'succeeded') {
        toast.success(`Rotina concluída: ${syncSummary(lastRun)}.`)
      } else {
        toast.error('Falha na sincronização; avisos atualizados.')
      }
    } catch (error) {
      showApiError(error)
    } finally {
      setRunning(false)
      // The sync brings people and Microsoft 365 licenses; the evaluation changes the alerts.
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: personKeys.all }),
        queryClient.invalidateQueries({ queryKey: licenseKeys.all }),
        queryClient.invalidateQueries({ queryKey: alertKeys.all }),
        queryClient.invalidateQueries({ queryKey: syncKeys.runs }),
      ])
    }
  }

  const lastRun = last.data?.run
  return (
    <div className="flex items-center gap-3">
      {lastRun && (
        <span className="text-muted-foreground text-xs">
          Última sincronização ({triggeredByLabel(lastRun.triggeredBy)}): {formatDateTime(lastRun.finishedAt)} —{' '}
          {lastRun.status === 'succeeded' ? syncSummary(lastRun) : 'falhou'}
        </span>
      )}
      <RequireAdmin>
        <Button variant="outline" onClick={run} disabled={running}>
          {running && <Loader2Icon className="animate-spin" />}
          Executar rotina (sincronizar e avaliar)
        </Button>
      </RequireAdmin>
    </div>
  )
}
