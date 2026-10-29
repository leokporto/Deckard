import { describe, expect, it } from 'vitest'
import type { AssetTimeline } from './api'
import { buildTimeline } from './timeline'

const assignment = (overrides: Partial<AssetTimeline['assignments'][number]>): AssetTimeline['assignments'][number] => ({
  id: 1,
  personId: 1,
  displayName: 'Ana',
  startDate: '2026-01-10',
  endDate: null,
  endReason: null,
  note: null,
  createdBy: 'admin@spin',
  createdAt: '2026-01-10T12:00:00+00:00',
  closedBy: null,
  closedAt: null,
  ...overrides,
})

describe('buildTimeline', () => {
  it('orders by effective date, then by recording moment on the same day', () => {
    const events = buildTimeline({
      assignments: [
        assignment({
          id: 1,
          endDate: '2026-02-01',
          endReason: 'transfer',
          closedBy: 'admin@spin',
          closedAt: '2026-02-01T15:00:00+00:00',
        }),
        assignment({ id: 2, displayName: 'Bruno', startDate: '2026-02-01', createdAt: '2026-02-01T15:00:01+00:00' }),
      ],
      statusChanges: [
        { id: 1, fromStatus: null, toStatus: 'in_stock', effectiveDate: '2026-01-02', note: null, createdBy: 'admin@spin', createdAt: '2026-01-02T10:00:00+00:00' },
        { id: 2, fromStatus: 'in_stock', toStatus: 'in_use', effectiveDate: '2026-01-10', note: null, createdBy: 'admin@spin', createdAt: '2026-01-10T12:00:00+00:00' },
      ],
    })

    expect(events.map((e) => e.key)).toEqual(['s-1', 'a-1-start', 's-2', 'a-1-end', 'a-2-start'])
    expect(events[3].description).toBe('Vínculo com Ana encerrado: transferência')
  })

  it('tags corrections on both start and end', () => {
    const events = buildTimeline({
      assignments: [
        assignment({
          endDate: '2026-01-10',
          endReason: 'correction',
          note: 'pessoa errada',
          closedBy: 'admin@spin',
          closedAt: '2026-01-11T12:00:00+00:00',
        }),
      ],
      statusChanges: [],
    })

    expect(events.map((e) => e.tag)).toEqual(['correction', 'correction'])
    expect(events[1].note).toBe('pessoa errada')
  })
})
