import { Link } from 'react-router-dom'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { alertCloseReasonLabels, alertSeverityLabels, formatDateTime, type AlertSeverity } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { cn } from '@/lib/utils'
import { useMarkRead, type AlertItem } from './api'
import { alertMessage } from './messages'

const severityClass: Record<AlertSeverity, string> = {
  critical: 'bg-destructive/10 text-destructive',
  warning: 'bg-amber-100 text-amber-900 dark:bg-amber-900/30 dark:text-amber-200',
  info: 'bg-secondary text-secondary-foreground',
}

export function SeverityBadge({ severity }: { severity: AlertSeverity }) {
  return <Badge className={severityClass[severity]}>{alertSeverityLabels[severity]}</Badge>
}

export function AlertCard({ alert }: { alert: AlertItem }) {
  const markRead = useMarkRead()
  const message = alertMessage(alert)
  const open = alert.closedAt === null

  async function read() {
    try {
      await markRead.mutateAsync(alert.id)
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <article
      aria-label={message.title}
      className={cn('space-y-1 rounded-md border p-3 text-sm', open && !alert.read && 'border-l-primary border-l-4')}
    >
      <div className="flex flex-wrap items-center gap-2">
        <SeverityBadge severity={alert.severity} />
        <span className="mr-auto font-medium">{message.title}</span>
        {open && alert.read && <span className="text-muted-foreground text-xs">Lido</span>}
        {open && !alert.read && (
          <Button size="sm" variant="outline" onClick={read} disabled={markRead.isPending}>
            Marcar como lido
          </Button>
        )}
      </div>
      <p>{message.description}</p>
      {message.links.length > 0 && (
        <p className="flex flex-wrap gap-x-3">
          {message.links.map((link) =>
            link.external ? (
              <a key={link.to} className="underline" href={link.to} target="_blank" rel="noreferrer">
                {link.label}
              </a>
            ) : (
              <Link key={link.to} className="underline" to={link.to}>
                {link.label}
              </Link>
            ),
          )}
        </p>
      )}
      <p className="text-muted-foreground text-xs">
        Surgiu em {formatDateTime(alert.openedAt)}
        {alert.closedAt !== null &&
          ` · Encerrado em ${formatDateTime(alert.closedAt)}${alert.closeReason ? ` (${alertCloseReasonLabels[alert.closeReason]})` : ''}`}
      </p>
    </article>
  )
}
