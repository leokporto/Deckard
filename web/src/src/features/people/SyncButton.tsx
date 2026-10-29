import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Loader2Icon } from 'lucide-react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { apiFetch } from '@/lib/api'
import { formatDateTime } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { personKeys } from './api'

interface SyncRun {
  id: number
  startedAt: string
  finishedAt: string
  triggeredBy: string
  status: 'succeeded' | 'failed'
  createdCount: number
  updatedCount: number
  disabledCount: number
  errorMessage: string | null
}

const lastSyncKey = ['sync-entra', 'last'] as const

function summary(run: SyncRun): string {
  return `${run.createdCount} criadas, ${run.updatedCount} atualizadas, ${run.disabledCount} desabilitadas`
}

export function SyncButton() {
  const queryClient = useQueryClient()
  const last = useQuery({
    queryKey: lastSyncKey,
    queryFn: () => apiFetch<{ run: SyncRun | null }>('/api/sync/entra/last'),
  })
  const sync = useMutation({
    // Excluded from the "database is starting" notice: a slow sync is usually Entra, not the database (FR-033).
    mutationKey: ['sync-entra'],
    mutationFn: () => apiFetch<SyncRun>('/api/sync/entra', { method: 'POST' }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: lastSyncKey }),
  })

  async function run() {
    try {
      const result = await sync.mutateAsync()
      toast.success(`Sincronização concluída: ${summary(result)}.`)
      await queryClient.invalidateQueries({ queryKey: personKeys.all })
    } catch (error) {
      showApiError(error)
    }
  }

  const lastRun = last.data?.run
  return (
    <div className="flex items-center gap-3">
      {lastRun && (
        <span className="text-muted-foreground text-xs">
          Última sincronização: {formatDateTime(lastRun.finishedAt)} —{' '}
          {lastRun.status === 'succeeded' ? summary(lastRun) : 'falhou'}
        </span>
      )}
      <RequireAdmin>
        <Button variant="outline" onClick={run} disabled={sync.isPending}>
          {sync.isPending && <Loader2Icon className="animate-spin" />}
          Sincronizar com o Entra ID
        </Button>
      </RequireAdmin>
    </div>
  )
}
