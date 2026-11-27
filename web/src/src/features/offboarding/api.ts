import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError, apiFetch, jsonBody } from '@/lib/api'
import type { LicenseSource, OffboardingStatus, OffboardingTaskKind, OffboardingTaskStatus } from '@/lib/format'
import { assetKeys } from '@/features/assets/api'
import { licenseKeys } from '@/features/licenses/api'
import { personKeys, type PersonDetail } from '@/features/people/api'
import { systemKeys } from '@/features/systems/api'

export type TaskItemKind = 'asset_assignment' | 'license_grant' | 'access_grant' | 'license'

export interface TaskItem {
  kind: TaskItemKind
  id: number
  /** "NB-0042 · Dell Latitude", "Claude Team", "ERP · joao.silva". */
  label: string
  /** Assignment, grant or access still open; for a holder task, the person still holds the license. */
  isOpen: boolean
  /** Only on reduce_seat: a manual license has its quantity reduced on "Desligar". */
  licenseSource: LicenseSource | null
}

export interface OffboardingTask {
  id: number
  kind: OffboardingTaskKind
  item: TaskItem
  dueDate: string | null
  status: OffboardingTaskStatus
  justification: string | null
  resolvedBy: string | null
  resolvedAt: string | null
  createdAt: string
}

export interface OffboardingSummary {
  id: number
  status: OffboardingStatus
  effectiveDate: string | null
  openedBy: string
  openedAt: string
  closedBy: string | null
  closedAt: string | null
  reinstatedBy: string | null
  reinstatedAt: string | null
  resolvedCount: number
  taskCount: number
}

export interface OffboardingDetail extends OffboardingSummary {
  person: { id: number; displayName: string }
  checklistGeneratedAt: string
  tasks: OffboardingTask[]
  /** Every task resolved and no granted item without a task. */
  canComplete: boolean
}

export const offboardingKeys = {
  all: ['offboardings'] as const,
  detail: (id: number) => ['offboardings', id] as const,
  forPerson: (personId: number) => [...personKeys.detail(personId), 'offboardings'] as const,
}

export function useOffboarding(id: number | null) {
  return useQuery({
    queryKey: offboardingKeys.detail(id ?? 0),
    queryFn: () => apiFetch<OffboardingDetail>(`/api/offboardings/${id}`),
    enabled: id !== null,
  })
}

export function usePersonOffboardings(personId: number) {
  return useQuery({
    queryKey: offboardingKeys.forPerson(personId),
    queryFn: () => apiFetch<OffboardingSummary[]>(`/api/persons/${personId}/offboardings`),
  })
}

function useInvalidateOffboardings() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: offboardingKeys.all }),
      queryClient.invalidateQueries({ queryKey: personKeys.all }),
    ])
}

/** "Iniciar desligamento": opens the offboarding (or returns the open one) without changing any link. */
export function useOpenOffboarding() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: (personId: number) => apiFetch<OffboardingDetail>(`/api/persons/${personId}/offboardings`, jsonBody({})),
    onSuccess: invalidate,
  })
}

export function useResolveTask() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: ({ taskId, status, justification }: { taskId: number; status: Exclude<OffboardingTaskStatus, 'pending'>; justification: string | null }) =>
      apiFetch<OffboardingTask>(`/api/offboarding-tasks/${taskId}/resolve`, jsonBody({ status, justification })),
    onSuccess: invalidate,
  })
}

export function useReopenTask() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: (taskId: number) => apiFetch<OffboardingTask>(`/api/offboarding-tasks/${taskId}/reopen`, jsonBody({})),
    onSuccess: invalidate,
  })
}

export function useRefreshChecklist() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: (offboardingId: number) => apiFetch<OffboardingDetail>(`/api/offboardings/${offboardingId}/refresh`, jsonBody({})),
    onSuccess: invalidate,
  })
}

/** "Desligar" closes assets, licenses and accesses of the person: every list that shows them is stale after it. */
export function useCompleteOffboarding() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ offboardingId, effectiveDate }: { offboardingId: number; effectiveDate: string | null }) =>
      apiFetch<OffboardingDetail>(`/api/offboardings/${offboardingId}/complete`, jsonBody({ effectiveDate })),
    onSuccess: () =>
      Promise.all(
        [offboardingKeys.all, personKeys.all, assetKeys.all, licenseKeys.all, systemKeys.all].map((queryKey) =>
          queryClient.invalidateQueries({ queryKey }),
        ),
      ),
  })
}

/** Cancels an open offboarding; no link changes and the checklist stays in history (FR-025). */
export function useCancelOffboarding() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: (offboardingId: number) => apiFetch<OffboardingDetail>(`/api/offboardings/${offboardingId}/cancel`, jsonBody({})),
    onSuccess: invalidate,
  })
}

/** "Reativar no Deckard": reopens nothing (FR-027). */
export function useReinstatePerson() {
  const invalidate = useInvalidateOffboardings()
  return useMutation({
    mutationFn: (personId: number) => apiFetch<PersonDetail>(`/api/persons/${personId}/reinstate`, jsonBody({})),
    onSuccess: invalidate,
  })
}

export interface ItemWithoutTask {
  kind: OffboardingTaskKind
  item: TaskItem
}

/** What a refused "Desligar" lists (FR-019). */
export interface MissingItems {
  pendingTasks: OffboardingTask[]
  itemsWithoutTask: ItemWithoutTask[]
}

export function missingItemsOf(error: unknown): MissingItems | null {
  if (!(error instanceof ApiError) || error.status !== 409) return null
  const missing = error.problem.missing
  return typeof missing === 'object' && missing !== null ? (missing as MissingItems) : null
}
