import { Link } from 'react-router-dom'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { assetStatusLabels, assetTypeLabels, endReasonLabels, formatDate } from '@/lib/format'
import { usePersonAssets } from './api'

/** Answers "whose machine was this before?" for the assets the person has today (FR-029, FR-030). */
export function PersonAssetsSection({ personId }: { personId: number }) {
  const assets = usePersonAssets(personId)

  if (assets.isPending) return <p className="text-muted-foreground text-sm">Carregando ativos…</p>
  if (assets.isError) return <p className="text-sm">Não foi possível carregar os ativos.</p>

  const { current, past } = assets.data

  return (
    <>
      <Card>
        <CardHeader>
          <CardTitle className="text-base">Ativos em uso</CardTitle>
        </CardHeader>
        <CardContent className="space-y-4 text-sm">
          {current.length === 0 && <p className="text-muted-foreground">Nenhum ativo com esta pessoa.</p>}
          {current.map((a) => (
            <div key={a.assignmentId}>
              <p>
                <Link className="font-medium underline" to={`/ativos/${a.assetId}`}>
                  {a.assetTag}
                </Link>{' '}
                {assetTypeLabels[a.assetType]}
                {a.model ? ` ${a.model}` : ''} — {assetStatusLabels[a.status]}, desde {formatDate(a.startDate)}
              </p>
              <p className="text-muted-foreground mt-1">Usado antes por:</p>
              {a.previousHolders.length === 0 ? (
                <p className="text-muted-foreground">ninguém registrado.</p>
              ) : (
                <ul className="list-disc pl-5">
                  {a.previousHolders.map((h) => (
                    <li key={`${h.personId}-${h.startDate}`}>
                      <Link className="underline" to={`/pessoas/${h.personId}`}>
                        {h.displayName}
                      </Link>{' '}
                      de {formatDate(h.startDate)} a {formatDate(h.endDate)}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ))}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle className="text-base">Ativos anteriores</CardTitle>
        </CardHeader>
        <CardContent className="text-sm">
          {past.length === 0 ? (
            <p className="text-muted-foreground">Nenhum ativo anterior.</p>
          ) : (
            <ul className="space-y-1">
              {past.map((a) => (
                <li key={a.assignmentId}>
                  <Link className="underline" to={`/ativos/${a.assetId}`}>
                    {a.assetTag}
                  </Link>{' '}
                  de {formatDate(a.startDate)} a {formatDate(a.endDate)} ({endReasonLabels[a.endReason].toLowerCase()})
                </li>
              ))}
            </ul>
          )}
        </CardContent>
      </Card>
    </>
  )
}
