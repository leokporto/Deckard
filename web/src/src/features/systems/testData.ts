import type { AccessGrant, AccessSystemListItem } from './api'

export function accessSystem(overrides: Partial<AccessSystemListItem> = {}): AccessSystemListItem {
  return { id: 1, name: 'ERP', description: null, isActive: true, openGrantCount: 0, ...overrides }
}

/** An open access of Ana to the ERP; override what the test needs. */
export function accessGrant(overrides: Partial<AccessGrant> = {}): AccessGrant {
  return {
    id: 10,
    system: { id: 1, name: 'ERP' },
    person: { id: 5, displayName: 'Ana' },
    account: 'ana.souza',
    startDate: '2026-01-10',
    endDate: null,
    endReason: null,
    note: null,
    createdBy: 'admin@spin',
    createdAt: '2026-01-10T12:00:00Z',
    closedBy: null,
    closedAt: null,
    ...overrides,
  }
}
