import type { AlertItem } from './api'

const base = {
  severity: 'warning',
  band: null,
  targetDate: null,
  licenseId: null,
  personId: null,
  assetId: null,
  openedAt: '2026-03-15T06:00:00Z',
  lastSeenAt: '2026-03-15T06:00:00Z',
  closedAt: null,
  closeReason: null,
  read: false,
} as const

export function overAllocated(overrides: Partial<AlertItem> = {}): AlertItem {
  return {
    ...base,
    id: 1,
    rule: 'over_allocated',
    licenseId: 7,
    payload: { licenseName: 'Office', quantity: 2, consumed: 3, excess: 1 },
    ...overrides,
  } as AlertItem
}

export function devTest(overrides: Partial<AlertItem> = {}): AlertItem {
  return {
    ...base,
    id: 2,
    rule: 'dev_test_in_production',
    severity: 'critical',
    licenseId: 8,
    assetId: 30,
    payload: { licenseName: 'Visual Studio', grantId: 77, assetId: 30, assetTag: 'SRV-01' },
    ...overrides,
  } as AlertItem
}

export function packageEnd(overrides: Partial<AlertItem> = {}): AlertItem {
  return {
    ...base,
    id: 3,
    rule: 'license_end',
    severity: 'info',
    band: 60,
    targetDate: '2027-06-30',
    licenseId: 9,
    payload: {
      licenseName: 'Benefícios Parceiro',
      kind: 'package',
      daysLeft: 25,
      children: [
        { licenseId: 10, name: 'Microsoft 365 E3', openGrants: 2 },
        { licenseId: 11, name: 'Visio', openGrants: 1 },
      ],
    },
    ...overrides,
  } as AlertItem
}
