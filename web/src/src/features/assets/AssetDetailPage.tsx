import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { EntityAlerts } from '@/features/alerts/EntityAlerts'
import { assetStatusLabels, assetTypeLabels, formatDate, serverEnvironmentLabels } from '@/lib/format'
import { useAsset } from './api'
import { AssetFormDialog } from './AssetForm'
import { MovementDialog, type MovementKind } from './MovementDialogs'
import { AssetLicensesSection } from './AssetLicensesSection'
import { AssetTimeline } from './AssetTimeline'
import { allowedStatusTargets, canAssign, isServer } from './rules'

export function AssetDetailPage() {
  const id = Number(useParams().id)
  const asset = useAsset(id)
  const [editing, setEditing] = useState(false)
  const [movement, setMovement] = useState<MovementKind | null>(null)

  if (asset.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (asset.isError) return <p className="text-sm">Ativo não encontrado.</p>

  const a = asset.data
  const hasHolder = a.currentHolder !== null

  const action = (kind: MovementKind, label: string, enabled: boolean) => (
    <RequireAdmin key={kind}>
      <Button variant="outline" size="sm" disabled={!enabled} onClick={() => setMovement(kind)}>
        {label}
      </Button>
    </RequireAdmin>
  )

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">
          {a.assetTag} <span className="text-muted-foreground text-base font-normal">{assetTypeLabels[a.type]}</span>
        </h1>
        <RequireAdmin>
          <Button variant="outline" onClick={() => setEditing(true)}>
            Editar
          </Button>
        </RequireAdmin>
      </div>

      <EntityAlerts assetId={a.id} />

      <div className="flex flex-wrap gap-2">
        {action('assign', 'Entregar', canAssign(a.status, hasHolder))}
        {action('transfer', 'Transferir', hasHolder)}
        {action('return', 'Devolver', hasHolder)}
        {action('status', 'Alterar estado', allowedStatusTargets(a.status, hasHolder).length > 0)}
        {action('correction', 'Corrigir lançamento', hasHolder)}
        {action('past', 'Registrar período anterior', true)}
      </div>

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            Situação <Badge variant="secondary">{assetStatusLabels[a.status]}</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-muted-foreground">Detentor atual</dt>
            <dd>
              {a.currentHolder ? (
                <>
                  <Link className="underline" to={`/pessoas/${a.currentHolder.personId}`}>
                    {a.currentHolder.displayName}
                  </Link>{' '}
                  desde {formatDate(a.currentHolder.startDate)}
                </>
              ) : (
                '—'
              )}
            </dd>
            <dt className="text-muted-foreground">Fabricante/Modelo</dt>
            <dd>{[a.manufacturer, a.model].filter(Boolean).join(' ') || '—'}</dd>
            <dt className="text-muted-foreground">Nº de série</dt>
            <dd>{a.serialNumber ?? '—'}</dd>
            <dt className="text-muted-foreground">Compra / garantia</dt>
            <dd>
              {a.purchaseDate ? formatDate(a.purchaseDate) : '—'} / {a.warrantyEnd ? formatDate(a.warrantyEnd) : '—'}
            </dd>
            {isServer(a.type) && (
              <>
                <dt className="text-muted-foreground">Ambiente / cores</dt>
                <dd>
                  {a.environment ? serverEnvironmentLabels[a.environment] : '—'} / {a.cpuCores ?? '—'}
                </dd>
              </>
            )}
            {a.host && (
              <>
                <dt className="text-muted-foreground">Hospedeiro</dt>
                <dd>
                  <Link className="underline" to={`/ativos/${a.host.assetId}`}>
                    {a.host.assetTag}
                  </Link>
                </dd>
              </>
            )}
            {a.hostedVms.length > 0 && (
              <>
                <dt className="text-muted-foreground">Servidores virtuais</dt>
                <dd className="flex flex-wrap gap-2">
                  {a.hostedVms.map((vm) => (
                    <Link key={vm.assetId} className="underline" to={`/ativos/${vm.assetId}`}>
                      {vm.assetTag}
                    </Link>
                  ))}
                </dd>
              </>
            )}
            <dt className="text-muted-foreground">Observações</dt>
            <dd className="whitespace-pre-line">{a.notes ?? '—'}</dd>
          </dl>
        </CardContent>
      </Card>

      <AssetLicensesSection assetId={a.id} />

      <AssetTimeline assetId={a.id} />

      <AssetFormDialog open={editing} onOpenChange={setEditing} asset={a} />
      <MovementDialog asset={a} kind={movement} onClose={() => setMovement(null)} />
    </div>
  )
}
