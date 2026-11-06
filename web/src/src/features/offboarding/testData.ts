import type { PersonDetail } from '@/features/people/api'
import type { OffboardingDetail, OffboardingTask } from './api'

export function offboardingTask(overrides: Partial<OffboardingTask> = {}): OffboardingTask {
  return {
    id: 100,
    kind: 'collect_asset',
    item: { kind: 'asset_assignment', id: 1, label: 'NB-0042 · Dell Latitude', isOpen: true, licenseSource: null },
    dueDate: null,
    status: 'pending',
    justification: null,
    resolvedBy: null,
    resolvedAt: null,
    createdAt: '2026-03-10T12:00:00Z',
    ...overrides,
  }
}

/** An open offboarding of João (person 5); override what the test needs. */
export function offboardingDetail(overrides: Partial<OffboardingDetail> = {}): OffboardingDetail {
  const tasks = overrides.tasks ?? [offboardingTask()]
  return {
    id: 50,
    status: 'open',
    effectiveDate: null,
    openedBy: 'admin@spin',
    openedAt: '2026-03-10T12:00:00Z',
    closedBy: null,
    closedAt: null,
    reinstatedBy: null,
    reinstatedAt: null,
    resolvedCount: tasks.filter((t) => t.status !== 'pending').length,
    taskCount: tasks.length,
    person: { id: 5, displayName: 'João' },
    checklistGeneratedAt: '2026-03-10T12:00:00Z',
    canComplete: tasks.every((t) => t.status !== 'pending'),
    ...overrides,
    tasks,
  }
}

export function personDetail(overrides: Partial<PersonDetail> = {}): PersonDetail {
  return {
    id: 5,
    source: 'manual',
    displayName: 'João',
    email: null,
    jobTitle: null,
    department: null,
    accountEnabled: null,
    isActive: true,
    openAssetCount: 0,
    offboardedOn: null,
    hasOpenOffboarding: true,
    phone: null,
    notes: null,
    entraObjectId: null,
    openOffboardingId: 50,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    ...overrides,
  }
}
