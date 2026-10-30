import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiFetch, jsonBody } from '@/lib/api'
import type {
  CostPeriod,
  GrantEndReason,
  LicenseBilling,
  LicenseKind,
  LicenseMetric,
  LicenseOrigin,
  LicenseSource,
} from '@/lib/format'
import { assetKeys } from '@/features/assets/api'
import { personKeys } from '@/features/people/api'

/** Always computed by the API (v_license_usage), never typed in. */
export interface LicenseUsage {
  consumed: number | null
  available: number | null
  effectiveEndDate: string | null
  endDateInherited: boolean
  overAllocated: boolean
  unassignedPaidSeats: number
}

export interface LicenseListItem {
  id: number
  kind: LicenseKind
  parentId: number | null
  name: string
  vendor: string | null
  metric: LicenseMetric | null
  quantity: number | null
  origin: LicenseOrigin | null
  billing: LicenseBilling | null
  nextBillingDate: string | null
  devTestOnly: boolean
  isActive: boolean
  source: LicenseSource
  usage: LicenseUsage
}

export interface LicenseRef {
  id: number
  name: string
}

/** Exactly one of personId and assetId; name is the person's name or the asset tag. */
export interface GrantTarget {
  personId: number | null
  assetId: number | null
  name: string
}

export interface LicenseGrant {
  id: number
  licenseId: number
  licenseName: string
  target: GrantTarget
  units: number | null
  source: LicenseSource
  startDate: string
  endDate: string | null
  endReason: GrantEndReason | null
  note: string | null
  createdBy: string
  createdAt: string
  closedBy: string | null
  closedAt: string | null
}

export interface LicenseDetail extends LicenseListItem {
  startDate: string | null
  endDate: string | null
  cost: number | null
  costPeriod: CostPeriod | null
  contract: string | null
  portalUrl: string | null
  holder: { personId: number; displayName: string } | null
  notes: string | null
  skuPartNumber: string | null
  package: LicenseRef | null
  children: { license: LicenseListItem; openGrants: LicenseGrant[] }[]
  openGrants: LicenseGrant[]
  closedGrants: LicenseGrant[]
  createdAt: string
  updatedAt: string
}

export interface LicenseFieldsRequest {
  parentId: number | null
  name: string
  vendor: string | null
  metric: LicenseMetric | null
  quantity: number | null
  origin: LicenseOrigin | null
  billing: LicenseBilling | null
  startDate: string | null
  endDate: string | null
  nextBillingDate: string | null
  cost: number | null
  costPeriod: CostPeriod | null
  contract: string | null
  portalUrl: string | null
  holderPersonId: number | null
  devTestOnly: boolean
  notes: string | null
}

export interface CreateLicenseRequest extends LicenseFieldsRequest {
  kind: LicenseKind
}

export interface GrantRequest {
  personId: number | null
  assetId: number | null
  units: number | null
  startDate: string | null
  note: string | null
}

export const licenseKeys = {
  all: ['licenses'] as const,
  detail: (id: number) => ['licenses', id] as const,
}

export function useLicenses() {
  return useQuery({ queryKey: licenseKeys.all, queryFn: () => apiFetch<LicenseListItem[]>('/api/licenses') })
}

export function useLicense(id: number) {
  return useQuery({ queryKey: licenseKeys.detail(id), queryFn: () => apiFetch<LicenseDetail>(`/api/licenses/${id}`) })
}

function useInvalidateLicenses() {
  const queryClient = useQueryClient()
  // Grants show on the person and asset screens too.
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: licenseKeys.all }),
      queryClient.invalidateQueries({ queryKey: personKeys.all }),
      queryClient.invalidateQueries({ queryKey: assetKeys.all }),
    ])
}

export function useCreateLicense() {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: (request: CreateLicenseRequest) => apiFetch<LicenseDetail>('/api/licenses', jsonBody(request)),
    onSuccess: invalidate,
  })
}

export function useUpdateLicense(id: number) {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: (request: LicenseFieldsRequest) => apiFetch<LicenseDetail>(`/api/licenses/${id}`, { ...jsonBody(request), method: 'PUT' }),
    onSuccess: invalidate,
  })
}

export function useSetLicenseActive(id: number) {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: (active: boolean) => apiFetch<LicenseDetail>(`/api/licenses/${id}/${active ? 'reactivate' : 'deactivate'}`, jsonBody({})),
    onSuccess: invalidate,
  })
}

export function useGrantLicense(id: number) {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: (request: GrantRequest) => apiFetch<LicenseGrant>(`/api/licenses/${id}/grants`, jsonBody(request)),
    onSuccess: invalidate,
  })
}

export function useEndGrant() {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: ({ grantId, endDate, note }: { grantId: number; endDate: string | null; note: string | null }) =>
      apiFetch<LicenseGrant>(`/api/license-grants/${grantId}/end`, jsonBody({ endDate, note })),
    onSuccess: invalidate,
  })
}

export function useCorrectGrant() {
  const invalidate = useInvalidateLicenses()
  return useMutation({
    mutationFn: ({ grantId, note }: { grantId: number; note: string }) =>
      apiFetch<LicenseGrant>(`/api/license-grants/${grantId}/correction`, jsonBody({ note })),
    onSuccess: invalidate,
  })
}

export interface PersonLicenses {
  open: LicenseGrant[]
  /** Corrections are left out: they never were real use. */
  past: LicenseGrant[]
  held: { license: LicenseListItem; openGrants: LicenseGrant[] }[]
}

export interface AssetLicenseGrant extends LicenseGrant {
  devTestOnly: boolean
  metric: LicenseMetric | null
}

export interface AssetLicenses {
  open: AssetLicenseGrant[]
  past: LicenseGrant[]
  /** Per-core licenses granted to the host of a virtual server; shown, never consumed. */
  coveredByHost: { host: { id: number; assetTag: string }; grants: LicenseGrant[] } | null
}

export function usePersonLicenses(id: number) {
  return useQuery({
    queryKey: [...personKeys.detail(id), 'licenses'],
    queryFn: () => apiFetch<PersonLicenses>(`/api/persons/${id}/licenses`),
  })
}

export function useAssetLicenses(id: number) {
  return useQuery({
    queryKey: [...assetKeys.detail(id), 'licenses'],
    queryFn: () => apiFetch<AssetLicenses>(`/api/assets/${id}/licenses`),
  })
}
