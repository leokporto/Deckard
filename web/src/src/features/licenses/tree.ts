import type { LicenseListItem } from './api'

export interface LicenseNode {
  license: LicenseListItem
  children: LicenseNode[]
}

/**
 * One level of packages built on the client from parentId (research R11). A package that matches shows
 * all its licenses; a license that matches shows under its package even when the package itself does not.
 */
export function buildLicenseTree(licenses: LicenseListItem[], matches: (license: LicenseListItem) => boolean): LicenseNode[] {
  const byId = new Map(licenses.map((l) => [l.id, l]))
  const childrenOf = new Map<number, LicenseListItem[]>()
  for (const l of licenses) {
    if (l.parentId !== null && byId.has(l.parentId)) {
      childrenOf.set(l.parentId, [...(childrenOf.get(l.parentId) ?? []), l])
    }
  }

  const leaf = (l: LicenseListItem): LicenseNode => ({ license: l, children: [] })
  const roots: LicenseNode[] = []
  for (const l of licenses) {
    if (l.parentId !== null && byId.has(l.parentId)) continue

    const children = childrenOf.get(l.id) ?? []
    if (matches(l)) {
      roots.push({ license: l, children: children.map(leaf) })
    } else {
      const matching = children.filter(matches)
      if (matching.length > 0) roots.push({ license: l, children: matching.map(leaf) })
    }
  }
  return roots
}
