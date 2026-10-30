import type { LicenseDetail, LicenseGrant } from './api'

/** A manual license with no grants; override what the test needs. */
export function licenseDetail(overrides: Partial<LicenseDetail> = {}): LicenseDetail {
  return {
    id: 1,
    kind: 'license',
    parentId: null,
    name: 'Advanced Installer',
    vendor: 'Caphyon',
    metric: 'per_person',
    quantity: 2,
    origin: 'retail',
    billing: 'fixed_cost',
    nextBillingDate: null,
    devTestOnly: false,
    isActive: true,
    source: 'manual',
    usage: {
      consumed: 0,
      available: 2,
      effectiveEndDate: null,
      endDateInherited: false,
      overAllocated: false,
      unassignedPaidSeats: 0,
    },
    startDate: null,
    endDate: null,
    cost: null,
    costPeriod: null,
    contract: null,
    portalUrl: null,
    holder: null,
    notes: null,
    skuPartNumber: null,
    package: null,
    children: [],
    openGrants: [],
    closedGrants: [],
    createdAt: '2026-03-01T12:00:00Z',
    updatedAt: '2026-03-01T12:00:00Z',
    ...overrides,
  }
}

export function licenseGrant(overrides: Partial<LicenseGrant> = {}): LicenseGrant {
  return {
    id: 10,
    licenseId: 1,
    licenseName: 'Advanced Installer',
    target: { personId: 5, assetId: null, name: 'Ana' },
    units: null,
    source: 'manual',
    startDate: '2026-03-01',
    endDate: null,
    endReason: null,
    note: null,
    createdBy: 'admin@spin',
    createdAt: '2026-03-01T12:00:00Z',
    closedBy: null,
    closedAt: null,
    ...overrides,
  }
}
