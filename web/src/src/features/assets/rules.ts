import type { AssetStatus, AssetType } from '@/lib/format'

export function isServer(type: AssetType): boolean {
  return type === 'physical_server' || type === 'virtual_server'
}

/**
 * Status changes the API accepts (AssetRules.ChangeStatus): the dialog only offers these.
 */
export function allowedStatusTargets(status: AssetStatus, hasHolder: boolean): AssetStatus[] {
  const targets: AssetStatus[] = []
  if (status === 'in_stock' || status === 'in_use') targets.push('in_repair')
  if (status === 'in_repair' && hasHolder) targets.push('in_use')
  if (!hasHolder && (status === 'in_repair' || status === 'retired' || status === 'lost')) targets.push('in_stock')
  if (status !== 'retired') targets.push('retired')
  if (status !== 'lost') targets.push('lost')
  return targets
}

export function canAssign(status: AssetStatus, hasHolder: boolean): boolean {
  return !hasHolder && (status === 'in_stock' || status === 'in_repair')
}
