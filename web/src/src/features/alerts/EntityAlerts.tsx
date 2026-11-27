import { useAlerts, type AlertFilter } from './api'
import { AlertCard } from './AlertCard'

type EntityAlertsProps = Pick<AlertFilter, 'licenseId' | 'personId' | 'assetId'>

/**
 * Open alerts about one license, person or asset (FR-026). Nothing for a Viewer (the query stays
 * disabled, FR-022) nor when there is no alert.
 */
export function EntityAlerts(props: EntityAlertsProps) {
  const alerts = useAlerts({ status: 'open', ...props })
  if (!alerts.data || alerts.data.length === 0) return null

  return (
    <section aria-label="Avisos" className="space-y-2">
      {alerts.data.map((alert) => (
        <AlertCard key={alert.id} alert={alert} />
      ))}
    </section>
  )
}
