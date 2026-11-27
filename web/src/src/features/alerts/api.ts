import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch } from '@/lib/api'
import type { AlertCloseReason, AlertRule, AlertSeverity, LicenseKind } from '@/lib/format'
import { useIsAdmin } from '@/features/access/useMe'

// Payloads by rule (data-model "Payload por regra"). Names are copied at evaluation time.

export interface LicenseEndPayload {
  licenseName: string
  kind: LicenseKind
  daysLeft: number
  /** Only for a package: the active children that inherit its validity. */
  children: { licenseId: number; name: string; openGrants: number }[]
}

export interface LicenseBillingPayload {
  licenseName: string
  kind: LicenseKind
  daysLeft: number
}

export interface SeatsUnassignedPayload {
  licenseName: string
  unassignedSeats: number
  nextBillingDate: string
  portalUrl: string | null
}

export interface OverAllocatedPayload {
  licenseName: string
  quantity: number
  consumed: number
  excess: number
}

export interface HolderInactivePayload {
  licenseName: string
  holderName: string
  holderDisabled: boolean
  holderOffboarded: boolean
  targets: { kind: 'person' | 'asset'; id: number; name: string }[]
}

export interface DevTestInProductionPayload {
  licenseName: string
  grantId: number
  assetId: number
  assetTag: string
}

/** `id` is the asset, the license or the access system, by `kind`. */
export interface PersonItem {
  kind: 'asset' | 'license' | 'access'
  id: number
  name: string
}

export interface DisabledAccountPayload {
  personName: string
  items: PersonItem[]
}

export interface OffboardedPayload {
  personName: string
  offboardedOn: string
  items: (PersonItem & { fromEntra: boolean })[]
}

export interface SyncFailedPayload {
  syncRunId: number
  startedAt: string
  errorMessage: string | null
}

interface AlertBase {
  id: number
  severity: AlertSeverity
  band: 60 | 30 | 7 | null
  targetDate: string | null
  licenseId: number | null
  personId: number | null
  assetId: number | null
  openedAt: string
  lastSeenAt: string
  closedAt: string | null
  closeReason: AlertCloseReason | null
  /** The signed-in Admin's own read mark. */
  read: boolean
}

export type AlertItem = AlertBase &
  (
    | { rule: 'license_end'; payload: LicenseEndPayload }
    | { rule: 'license_billing'; payload: LicenseBillingPayload }
    | { rule: 'seats_unassigned'; payload: SeatsUnassignedPayload }
    | { rule: 'over_allocated'; payload: OverAllocatedPayload }
    | { rule: 'holder_inactive'; payload: HolderInactivePayload }
    | { rule: 'dev_test_in_production'; payload: DevTestInProductionPayload }
    | { rule: 'disabled_account_with_items'; payload: DisabledAccountPayload }
    | { rule: 'offboarded_with_items'; payload: OffboardedPayload }
    | { rule: 'sync_failed'; payload: SyncFailedPayload }
  )

export interface AlertFilter {
  status?: 'open' | 'closed'
  severity?: AlertSeverity
  rule?: AlertRule
  read?: boolean
  licenseId?: number
  personId?: number
  assetId?: number
}

export const alertKeys = {
  all: ['alerts'] as const,
  list: (filter: AlertFilter) => ['alerts', 'list', filter] as const,
  unreadCount: ['alerts', 'unread-count'] as const,
}

function toQuery(filter: AlertFilter): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(filter)) {
    if (value !== undefined) params.set(key, String(value))
  }
  const query = params.toString()
  return query ? `?${query}` : ''
}

/** Alerts exist only for Admins (FR-022): for a Viewer the query never runs. */
export function useAlerts(filter: AlertFilter) {
  const isAdmin = useIsAdmin()
  return useQuery({
    queryKey: alertKeys.list(filter),
    queryFn: () => apiFetch<AlertItem[]>(`/api/alerts${toQuery(filter)}`),
    enabled: isAdmin,
  })
}

/** Refetched every 60 s, without real time (research R9). */
export function useUnreadAlertCount() {
  const isAdmin = useIsAdmin()
  return useQuery({
    queryKey: alertKeys.unreadCount,
    queryFn: () => apiFetch<{ count: number }>('/api/alerts/unread-count'),
    refetchInterval: 60_000,
    enabled: isAdmin,
  })
}

export function useMarkRead() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: number) => apiFetch<void>(`/api/alerts/${id}/read`, { method: 'POST' }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: alertKeys.all }),
  })
}

export function useMarkAllRead() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => apiFetch<{ marked: number }>('/api/alerts/read-all', { method: 'POST' }),
    onSettled: () => queryClient.invalidateQueries({ queryKey: alertKeys.all }),
  })
}

// Daily routine and sync history (contract "Rotina", "Sincronizações").

export interface SyncRun {
  id: number
  startedAt: string
  finishedAt: string
  /** The Admin who triggered it, or "scheduler" for the scheduled run. */
  triggeredBy: string
  status: 'succeeded' | 'failed'
  createdCount: number
  updatedCount: number
  disabledCount: number
  licensesCreated: number
  licensesUpdated: number
  licensesDeactivated: number
  grantsOpened: number
  grantsClosed: number
  errorMessage: string | null
}

export interface RoutineAccepted {
  acceptedAt: string
  triggeredBy: string
}

export interface RoutineStatus {
  running: boolean
  startedAt: string | null
  triggeredBy: string | null
}

export const SCHEDULER_ORIGIN = 'scheduler'

export const syncKeys = {
  last: ['sync-entra', 'last'] as const,
  runs: ['sync-entra', 'runs'] as const,
}

export function triggeredByLabel(triggeredBy: string): string {
  return triggeredBy === SCHEDULER_ORIGIN ? 'agendada' : triggeredBy
}

export function syncSummary(run: SyncRun): string {
  return (
    `pessoas: ${run.createdCount} criadas, ${run.updatedCount} atualizadas, ${run.disabledCount} desabilitadas; ` +
    `licenças: ${run.licensesCreated} criadas, ${run.licensesUpdated} atualizadas, ${run.licensesDeactivated} desativadas; ` +
    `concessões: ${run.grantsOpened} abertas, ${run.grantsClosed} encerradas`
  )
}

export function useLastSync() {
  return useQuery({ queryKey: syncKeys.last, queryFn: () => apiFetch<{ run: SyncRun | null }>('/api/sync/entra/last') })
}

export function useSyncRuns() {
  const isAdmin = useIsAdmin()
  return useQuery({
    queryKey: syncKeys.runs,
    queryFn: () => apiFetch<SyncRun[]>('/api/sync/entra/runs?limit=30'),
    enabled: isAdmin,
  })
}
