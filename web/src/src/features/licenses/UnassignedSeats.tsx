import { Badge } from '@/components/ui/badge'
import { formatDate } from '@/lib/format'
import type { LicenseListItem } from './api'

/**
 * FR-023: releasing a seat in Deckard does not lower the bill; the quantity has to be reduced in the
 * vendor portal before the next billing date. Renders nothing when every paid seat has an owner.
 */
export function UnassignedSeats({ license }: { license: Pick<LicenseListItem, 'usage' | 'nextBillingDate'> }) {
  const count = license.usage.unassignedPaidSeats
  if (count <= 0) return null

  const seats = count === 1 ? '1 seat pago sem dono' : `${count} seats pagos sem dono`
  const billing = license.nextBillingDate ? ` · próxima cobrança em ${formatDate(license.nextBillingDate)}` : ''
  return (
    <Badge variant="outline" className="border-amber-500 text-amber-700">
      {seats}
      {billing}
    </Badge>
  )
}
