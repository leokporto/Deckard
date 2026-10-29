import { assetStatusLabels, endReasonLabels } from '@/lib/format'
import type { AssetTimeline } from './api'

export type TimelineTag = 'correction' | 'retroactive' | null

export interface TimelineEvent {
  key: string
  date: string
  recordedAt: string
  author: string
  description: string
  tag: TimelineTag
  note: string | null
}

/**
 * Interleaves assignments (as start and end events) and status changes by effective date and,
 * on the same day, by when they were recorded (research R11).
 */
export function buildTimeline(timeline: AssetTimeline): TimelineEvent[] {
  const events: TimelineEvent[] = []

  for (const a of timeline.assignments) {
    const tag: TimelineTag = a.endReason === 'correction' ? 'correction' : a.endReason === 'retroactive' ? 'retroactive' : null
    events.push({
      key: `a-${a.id}-start`,
      date: a.startDate,
      recordedAt: a.createdAt,
      author: a.createdBy,
      description: `Vínculo com ${a.displayName} iniciado`,
      tag,
      note: a.endReason === null ? a.note : null,
    })
    if (a.endDate !== null && a.endReason !== null && a.closedAt !== null && a.closedBy !== null) {
      events.push({
        key: `a-${a.id}-end`,
        date: a.endDate,
        recordedAt: a.closedAt,
        author: a.closedBy,
        description: `Vínculo com ${a.displayName} encerrado: ${endReasonLabels[a.endReason].toLowerCase()}`,
        tag,
        note: a.note,
      })
    }
  }

  for (const c of timeline.statusChanges) {
    events.push({
      key: `s-${c.id}`,
      date: c.effectiveDate,
      recordedAt: c.createdAt,
      author: c.createdBy,
      description:
        c.fromStatus === null
          ? `Cadastrado como "${assetStatusLabels[c.toStatus]}"`
          : `Estado: ${assetStatusLabels[c.fromStatus]} → ${assetStatusLabels[c.toStatus]}`,
      tag: null,
      note: c.note,
    })
  }

  return events.sort((x, y) => x.date.localeCompare(y.date) || x.recordedAt.localeCompare(y.recordedAt))
}
