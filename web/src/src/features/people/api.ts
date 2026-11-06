import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch, jsonBody } from '@/lib/api'
import type { AssetStatus, AssetType, AssignmentEndReason, PersonSource } from '@/lib/format'

export interface PersonListItem {
  id: number
  source: PersonSource
  displayName: string
  email: string | null
  jobTitle: string | null
  department: string | null
  accountEnabled: boolean | null
  isActive: boolean
  openAssetCount: number
  /** Effective date when the person is offboarded in Deckard (FR-031); independent of the Entra account. */
  offboardedOn: string | null
  hasOpenOffboarding: boolean
}

export interface PersonDetail extends PersonListItem {
  phone: string | null
  notes: string | null
  entraObjectId: string | null
  openOffboardingId: number | null
  createdAt: string
  updatedAt: string
}

export interface PersonRequest {
  displayName: string
  email: string | null
  jobTitle: string | null
  department: string | null
  phone: string | null
  notes: string | null
}

export const personKeys = {
  all: ['persons'] as const,
  detail: (id: number) => ['persons', id] as const,
}

export function usePeople() {
  return useQuery({ queryKey: personKeys.all, queryFn: () => apiFetch<PersonListItem[]>('/api/persons') })
}

export function usePerson(id: number) {
  return useQuery({ queryKey: personKeys.detail(id), queryFn: () => apiFetch<PersonDetail>(`/api/persons/${id}`) })
}

export interface PersonAssets {
  current: {
    assignmentId: number
    assetId: number
    assetTag: string
    assetType: AssetType
    model: string | null
    status: AssetStatus
    startDate: string
    previousHolders: { personId: number; displayName: string; startDate: string; endDate: string }[]
  }[]
  past: {
    assignmentId: number
    assetId: number
    assetTag: string
    assetType: AssetType
    model: string | null
    startDate: string
    endDate: string
    endReason: AssignmentEndReason
  }[]
}

export function usePersonAssets(id: number) {
  return useQuery({
    queryKey: [...personKeys.detail(id), 'assets'],
    queryFn: () => apiFetch<PersonAssets>(`/api/persons/${id}/assets`),
  })
}

export function useCreatePerson() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: PersonRequest) => apiFetch<PersonDetail>('/api/persons', jsonBody(request)),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: personKeys.all }),
  })
}

export function useUpdatePerson(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: PersonRequest) =>
      apiFetch<PersonDetail>(`/api/persons/${id}`, { ...jsonBody(request), method: 'PUT' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: personKeys.all }),
  })
}

export function useSetPersonActive(id: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (active: boolean) =>
      apiFetch<PersonDetail>(`/api/persons/${id}/${active ? 'reactivate' : 'deactivate'}`, { method: 'POST' }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: personKeys.all }),
  })
}

export function personSituation(person: Pick<PersonListItem, 'source' | 'accountEnabled' | 'isActive'>): string {
  if (person.source === 'entra') return person.accountEnabled ? 'Habilitada' : 'Desabilitada'
  return person.isActive ? 'Ativa' : 'Desativada'
}
