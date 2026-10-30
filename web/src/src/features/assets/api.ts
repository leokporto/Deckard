import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch, jsonBody } from '@/lib/api'
import type { AssetStatus, AssetType, AssignmentEndReason, ServerEnvironment } from '@/lib/format'
import { personKeys } from '@/features/people/api'
import { licenseKeys } from '@/features/licenses/api'

export interface CurrentHolder {
  personId: number
  displayName: string
  startDate: string
}

export interface AssetRef {
  assetId: number
  assetTag: string
}

export interface AssetListItem {
  id: number
  assetTag: string
  type: AssetType
  status: AssetStatus
  serialNumber: string | null
  manufacturer: string | null
  model: string | null
  currentHolder: CurrentHolder | null
}

export interface AssetDetail extends AssetListItem {
  purchaseDate: string | null
  warrantyEnd: string | null
  environment: ServerEnvironment | null
  cpuCores: number | null
  host: AssetRef | null
  hostedVms: AssetRef[]
  notes: string | null
  createdAt: string
  updatedAt: string
}

export interface AssetFieldsRequest {
  assetTag: string
  serialNumber: string | null
  manufacturer: string | null
  model: string | null
  purchaseDate: string | null
  warrantyEnd: string | null
  environment: ServerEnvironment | null
  cpuCores: number | null
  hostAssetId: number | null
  notes: string | null
}

export interface CreateAssetRequest extends AssetFieldsRequest {
  type: AssetType
}

export interface AssetTimeline {
  assignments: {
    id: number
    personId: number
    displayName: string
    startDate: string
    endDate: string | null
    endReason: AssignmentEndReason | null
    note: string | null
    createdBy: string
    createdAt: string
    closedBy: string | null
    closedAt: string | null
  }[]
  statusChanges: {
    id: number
    fromStatus: AssetStatus | null
    toStatus: AssetStatus
    effectiveDate: string
    note: string | null
    createdBy: string
    createdAt: string
  }[]
}

export const assetKeys = {
  all: ['assets'] as const,
  detail: (id: number) => ['assets', id] as const,
  timeline: (id: number) => ['assets', id, 'timeline'] as const,
}

export function useAssets() {
  return useQuery({ queryKey: assetKeys.all, queryFn: () => apiFetch<AssetListItem[]>('/api/assets') })
}

export function useAsset(id: number) {
  return useQuery({ queryKey: assetKeys.detail(id), queryFn: () => apiFetch<AssetDetail>(`/api/assets/${id}`) })
}

function useInvalidateAssets() {
  const queryClient = useQueryClient()
  // Movements change holders, so people (open asset counts, current assets) are refreshed too; retiring or
  // losing an asset ends its license grants (feature 003), so licenses are refreshed as well.
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: assetKeys.all }),
      queryClient.invalidateQueries({ queryKey: personKeys.all }),
      queryClient.invalidateQueries({ queryKey: licenseKeys.all }),
    ])
}

export function useCreateAsset() {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (request: CreateAssetRequest) => apiFetch<AssetDetail>('/api/assets', jsonBody(request)),
    onSuccess: invalidate,
  })
}

export function useUpdateAsset(id: number) {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (request: AssetFieldsRequest) => apiFetch<AssetDetail>(`/api/assets/${id}`, { ...jsonBody(request), method: 'PUT' }),
    onSuccess: invalidate,
  })
}

export type Movement =
  | { action: 'assign'; body: { personId: number; effectiveDate: string | null; note: string | null } }
  | { action: 'transfer'; body: { personId: number; effectiveDate: string | null; note: string | null } }
  | { action: 'return'; body: { targetStatus: AssetStatus; effectiveDate: string | null; note: string | null } }
  | { action: 'status'; body: { status: AssetStatus; effectiveDate: string | null; note: string | null } }
  | { action: 'correction'; body: { note: string } }
  | { action: 'past-assignments'; body: { personId: number; startDate: string; endDate: string; note: string | null } }

export function useMovement(id: number) {
  const invalidate = useInvalidateAssets()
  return useMutation({
    mutationFn: (movement: Movement) => apiFetch<AssetDetail>(`/api/assets/${id}/${movement.action}`, jsonBody(movement.body)),
    onSuccess: invalidate,
  })
}
