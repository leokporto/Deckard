import { Link } from 'react-router-dom'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { usePersonOffboardings } from '@/features/offboarding/api'
import { formatDate, formatDateTime, offboardingStatusLabels } from '@/lib/format'

/** Completed and cancelled offboardings of the person, each with its checklist (FR-031, SC-006). */
export function PersonOffboardingsSection({ personId }: { personId: number }) {
  const offboardings = usePersonOffboardings(personId)

  if (offboardings.isPending || offboardings.isError) return null
  const past = offboardings.data.filter((o) => o.status !== 'open')
  if (past.length === 0) return null

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-base">Desligamentos</CardTitle>
      </CardHeader>
      <CardContent className="text-sm">
        <ul className="space-y-1" aria-label="Desligamentos">
          {past.map((o) => (
            <li key={o.id}>
              <Link className="font-medium underline" to={`/pessoas/${personId}/desligamento?id=${o.id}`}>
                {offboardingStatusLabels[o.status]}
                {o.effectiveDate && ` em ${formatDate(o.effectiveDate)}`}
              </Link>{' '}
              — aberto por {o.openedBy} em {formatDateTime(o.openedAt)}
              {o.closedBy && `, ${o.status === 'cancelled' ? 'cancelado' : 'concluído'} por ${o.closedBy}`} · {o.resolvedCount} /{' '}
              {o.taskCount} tarefas resolvidas
              {o.reinstatedBy && o.reinstatedAt && (
                <span className="text-muted-foreground">
                  {' '}
                  · reativada no Deckard por {o.reinstatedBy} em {formatDateTime(o.reinstatedAt)}
                </span>
              )}
            </li>
          ))}
        </ul>
      </CardContent>
    </Card>
  )
}
