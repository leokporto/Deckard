import { useQuery } from '@tanstack/react-query'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { apiFetch } from '@/lib/api'
import { formatDate, formatDateTime } from '@/lib/format'
import { assetKeys, type AssetTimeline } from './api'
import { buildTimeline } from './timeline'

export function AssetTimeline({ assetId }: { assetId: number }) {
  const timeline = useQuery({
    queryKey: assetKeys.timeline(assetId),
    queryFn: () => apiFetch<AssetTimeline>(`/api/assets/${assetId}/timeline`),
  })

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-base">Linha do tempo</CardTitle>
      </CardHeader>
      <CardContent>
        {timeline.isPending ? (
          <p className="text-muted-foreground text-sm">Carregando…</p>
        ) : timeline.isError ? (
          <p className="text-sm">Não foi possível carregar a linha do tempo.</p>
        ) : (
          <ol className="border-l pl-4">
            {buildTimeline(timeline.data).map((event) => (
              <li key={event.key} className={`relative pb-4 text-sm ${event.tag === 'correction' ? 'text-muted-foreground' : ''}`}>
                <span className="bg-foreground absolute top-1.5 -left-[1.3rem] size-2 rounded-full" />
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-medium">{formatDate(event.date)}</span>
                  <span className={event.tag === 'correction' ? 'line-through' : undefined}>{event.description}</span>
                  {event.tag === 'correction' && <Badge variant="destructive">Correção</Badge>}
                  {event.tag === 'retroactive' && <Badge variant="outline">Registro retroativo</Badge>}
                </div>
                {event.note && <p className="mt-1 whitespace-pre-line">{event.note}</p>}
                <p className="text-muted-foreground mt-1 text-xs">
                  Registrado por {event.author} em {formatDateTime(event.recordedAt)}
                </p>
              </li>
            ))}
          </ol>
        )}
      </CardContent>
    </Card>
  )
}
