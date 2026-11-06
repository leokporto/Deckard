import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch, jsonBody } from '@/lib/api'
import type { AccessEndReason } from '@/lib/format'
import { personKeys } from '@/features/people/api'

export interface AccessSystemListItem {
  id: number
  name: string
  description: string | null
  isActive: boolean
  openGrantCount: number
}

/** A person's account on a system. A correction has endReason "correction" and an empty period. */
export interface AccessGrant {
  id: number
  system: { id: number; name: string }
  person: { id: number; displayName: string }
  account: string
  startDate: string
  endDate: string | null
  endReason: AccessEndReason | null
  note: string | null
  createdBy: string
  createdAt: string
  closedBy: string | null
  closedAt: string | null
}

export interface AccessSystemDetail extends AccessSystemListItem {
  notes: string | null
  openGrants: AccessGrant[]
  createdAt: string
  updatedAt: string
}

export interface SystemRequest {
  name: string
  description: string | null
  notes: string | null
}

export interface AccessGrantRequest {
  systemId: number
  personId: number
  account: string
  startDate: string | null
  note: string | null
}

export const systemKeys = {
  all: ['access-systems'] as const,
  detail: (id: number) => ['access-systems', id] as const,
}

export const personAccessesKey = (personId: number) => [...personKeys.detail(personId), 'accesses'] as const

export function useSystems() {
  return useQuery({ queryKey: systemKeys.all, queryFn: () => apiFetch<AccessSystemListItem[]>('/api/access-systems') })
}

export function useSystem(id: number) {
  return useQuery({ queryKey: systemKeys.detail(id), queryFn: () => apiFetch<AccessSystemDetail>(`/api/access-systems/${id}`) })
}

export function usePersonAccesses(personId: number) {
  return useQuery({ queryKey: personAccessesKey(personId), queryFn: () => apiFetch<AccessGrant[]>(`/api/persons/${personId}/accesses`) })
}

function useInvalidateAccesses() {
  const queryClient = useQueryClient()
  // Accesses show on the system and on the person screens.
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: systemKeys.all }),
      queryClient.invalidateQueries({ queryKey: personKeys.all }),
    ])
}

export function useCreateSystem() {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: (request: SystemRequest) => apiFetch<AccessSystemDetail>('/api/access-systems', jsonBody(request)),
    onSuccess: invalidate,
  })
}

export function useUpdateSystem(id: number) {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: (request: SystemRequest) =>
      apiFetch<AccessSystemDetail>(`/api/access-systems/${id}`, { ...jsonBody(request), method: 'PUT' }),
    onSuccess: invalidate,
  })
}

/** Deactivation is refused (409) while the system has open accesses; the refusal lists them in "openGrants". */
export function useSetSystemActive(id: number) {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: (active: boolean) =>
      apiFetch<AccessSystemDetail>(`/api/access-systems/${id}/${active ? 'reactivate' : 'deactivate'}`, jsonBody({})),
    onSuccess: invalidate,
  })
}

export function useGrantAccess() {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: (request: AccessGrantRequest) => apiFetch<AccessGrant>('/api/access-grants', jsonBody(request)),
    onSuccess: invalidate,
  })
}

export function useRevokeAccess() {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: ({ grantId, endDate, note }: { grantId: number; endDate: string | null; note: string | null }) =>
      apiFetch<AccessGrant>(`/api/access-grants/${grantId}/revoke`, jsonBody({ endDate, note })),
    onSuccess: invalidate,
  })
}

export function useCorrectAccess() {
  const invalidate = useInvalidateAccesses()
  return useMutation({
    mutationFn: ({ grantId, note }: { grantId: number; note: string }) =>
      apiFetch<AccessGrant>(`/api/access-grants/${grantId}/correction`, jsonBody({ note })),
    onSuccess: invalidate,
  })
}
