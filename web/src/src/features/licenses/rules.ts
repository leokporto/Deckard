import type { LicenseMetric } from '@/lib/format'

export type TargetKind = 'person' | 'asset'

/** FR-004: the metric decides which kind of target a grant may have. */
export function targetKindsFor(metric: LicenseMetric | null): TargetKind[] {
  switch (metric) {
    case 'per_person':
      return ['person']
    case 'per_device':
    case 'per_core':
      return ['asset']
    case 'shared':
      return ['person', 'asset']
    default:
      return []
  }
}

export function isHttpUrl(value: string): boolean {
  try {
    const url = new URL(value)
    return url.protocol === 'http:' || url.protocol === 'https:'
  } catch {
    return false
  }
}
