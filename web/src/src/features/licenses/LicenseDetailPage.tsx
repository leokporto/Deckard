import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { EntityAlerts } from '@/features/alerts/EntityAlerts'
import {
  costPeriodLabels,
  formatCurrency,
  formatDate,
  formatDateTime,
  grantEndReasonLabels,
  licenseBillingLabels,
  licenseKindLabels,
  licenseMetricLabels,
  licenseOriginLabels,
  licenseSourceLabels,
} from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { useLicense, useSetLicenseActive, type LicenseDetail, type LicenseGrant, type LicenseUsage } from './api'
import { CloseGrantDialog, GrantDialog, type CloseGrantMode } from './GrantDialogs'
import { LicenseFormDialog } from './LicenseForm'
import { UnassignedSeats } from './UnassignedSeats'

const dash = '—'

export function GrantTargetLink({ grant }: { grant: LicenseGrant }) {
  const { personId, assetId, name } = grant.target
  const to = personId !== null ? `/pessoas/${personId}` : `/ativos/${assetId}`
  return (
    <Link className="underline" to={to}>
      {name}
    </Link>
  )
}

export function LicenseDetailPage() {
  const id = Number(useParams().id)
  const license = useLicense(id)
  const setActive = useSetLicenseActive(id)
  const [editing, setEditing] = useState(false)
  const [granting, setGranting] = useState(false)
  const [closing, setClosing] = useState<{ grant: LicenseGrant; mode: CloseGrantMode } | null>(null)

  if (license.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (license.isError) return <p className="text-sm">Licença não encontrada.</p>

  const l = license.data
  const isPackage = l.kind === 'package'
  const manual = l.source === 'manual'

  async function toggleActive() {
    try {
      await setActive.mutateAsync(!l.isActive)
      toast.success(l.isActive ? 'Licença desativada.' : 'Licença reativada.')
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto flex flex-wrap items-center gap-2 text-xl font-semibold">
          {l.name}
          {isPackage && <Badge variant="outline">{licenseKindLabels.package}</Badge>}
          {l.usage.overAllocated && <Badge variant="destructive">Sobrealocada</Badge>}
          {!l.isActive && <Badge variant="secondary">Desativada</Badge>}
          <UnassignedSeats license={l} />
        </h1>
        <RequireAdmin>
          <Button variant="outline" onClick={() => setEditing(true)}>
            Editar
          </Button>
        </RequireAdmin>
        {manual && (
          <RequireAdmin>
            <Button variant="outline" onClick={toggleActive} disabled={setActive.isPending}>
              {l.isActive ? 'Desativar' : 'Reativar'}
            </Button>
          </RequireAdmin>
        )}
        {!isPackage && manual && (
          <RequireAdmin>
            <Button onClick={() => setGranting(true)} disabled={!l.isActive}>
              Conceder
            </Button>
          </RequireAdmin>
        )}
      </div>

      <EntityAlerts licenseId={l.id} />

      <Card>
        <CardHeader>
          <CardTitle className="text-base">Dados</CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-muted-foreground">Fornecedor</dt>
            <dd>{l.vendor ?? dash}</dd>
            {l.package && (
              <>
                <dt className="text-muted-foreground">Pacote</dt>
                <dd>
                  <Link className="underline" to={`/licencas/${l.package.id}`}>
                    {l.package.name}
                  </Link>
                </dd>
              </>
            )}
            {!isPackage && (
              <>
                <dt className="text-muted-foreground">Métrica</dt>
                <dd>{l.metric ? licenseMetricLabels[l.metric] : dash}</dd>
                <dt className="text-muted-foreground">Quantidade / consumo / disponível</dt>
                <dd>
                  {l.quantity ?? dash} / {l.usage.consumed ?? dash} / {l.metric === 'shared' ? dash : (l.usage.available ?? dash)}
                </dd>
              </>
            )}
            <dt className="text-muted-foreground">Origem</dt>
            <dd>{l.origin ? licenseOriginLabels[l.origin] : dash}</dd>
            <dt className="text-muted-foreground">Cobrança</dt>
            <dd>{l.billing ? licenseBillingLabels[l.billing] : dash}</dd>
            <dt className="text-muted-foreground">Vigência</dt>
            <dd>
              {l.startDate ? formatDate(l.startDate) : dash} a {l.endDate ? formatDate(l.endDate) : dash}
            </dd>
            <dt className="text-muted-foreground">Validade efetiva</dt>
            <dd>
              <EffectiveEndDate usage={l.usage} />
            </dd>
            <dt className="text-muted-foreground">Próxima cobrança</dt>
            <dd>{l.nextBillingDate ? formatDate(l.nextBillingDate) : dash}</dd>
            <dt className="text-muted-foreground">Custo</dt>
            <dd>{l.cost !== null ? `${formatCurrency(l.cost)}${l.costPeriod ? ` (${costPeriodLabels[l.costPeriod]})` : ''}` : dash}</dd>
            <dt className="text-muted-foreground">Contrato</dt>
            <dd>{l.contract ?? dash}</dd>
            <dt className="text-muted-foreground">Portal do fornecedor</dt>
            <dd>
              {l.portalUrl ? (
                <a className="underline" href={l.portalUrl} target="_blank" rel="noreferrer">
                  {l.portalUrl}
                </a>
              ) : (
                dash
              )}
            </dd>
            <dt className="text-muted-foreground">Titular</dt>
            <dd>
              {l.holder ? (
                <Link className="underline" to={`/pessoas/${l.holder.personId}`}>
                  {l.holder.displayName}
                </Link>
              ) : (
                dash
              )}
            </dd>
            <dt className="text-muted-foreground">Restrita a dev/teste</dt>
            <dd>{l.devTestOnly ? 'Sim' : 'Não'}</dd>
            <dt className="text-muted-foreground">Procedência</dt>
            <dd>
              {licenseSourceLabels[l.source]}
              {l.skuPartNumber ? ` (${l.skuPartNumber})` : ''}
            </dd>
            <dt className="text-muted-foreground">Observações</dt>
            <dd className="whitespace-pre-line">{l.notes ?? dash}</dd>
          </dl>
        </CardContent>
      </Card>

      {isPackage && (
        <Card>
          <CardHeader>
            <CardTitle className="text-base">Licenças do pacote</CardTitle>
          </CardHeader>
          <CardContent>
            <PackageChildren children={l.children} />
          </CardContent>
        </Card>
      )}

      {!isPackage && (
        <Card>
          <CardHeader>
            <CardTitle className="text-base">{l.metric === 'shared' ? 'Quem usa' : 'Concessões abertas'}</CardTitle>
          </CardHeader>
          <CardContent>
            <GrantTable
              grants={l.openGrants}
              showUnits={l.metric === 'per_core'}
              empty="Nenhuma concessão aberta."
              actions={(grant) =>
                grant.source === 'manual' && (
                  <span className="flex gap-2">
                    <RequireAdmin>
                      <Button variant="outline" size="sm" onClick={() => setClosing({ grant, mode: 'end' })}>
                        Encerrar
                      </Button>
                    </RequireAdmin>
                    <RequireAdmin>
                      <Button variant="outline" size="sm" onClick={() => setClosing({ grant, mode: 'correct' })}>
                        Corrigir
                      </Button>
                    </RequireAdmin>
                  </span>
                )
              }
            />
          </CardContent>
        </Card>
      )}

      {!isPackage && (
        <Card>
          <CardHeader>
            <CardTitle className="text-base">Histórico de concessões</CardTitle>
          </CardHeader>
          <CardContent>
            <GrantTable grants={l.closedGrants} showUnits={l.metric === 'per_core'} closed empty="Nenhuma concessão encerrada." />
          </CardContent>
        </Card>
      )}

      <LicenseFormDialog open={editing} onOpenChange={setEditing} license={l} />
      <GrantDialog license={l} open={granting} onClose={() => setGranting(false)} />
      <CloseGrantDialog grant={closing?.grant ?? null} mode={closing?.mode ?? 'end'} onClose={() => setClosing(null)} />
    </div>
  )
}

/** FR-009: a child without its own end date shows the package's, marked as inherited. */
export function EffectiveEndDate({ usage }: { usage: LicenseUsage }) {
  if (!usage.effectiveEndDate) return <>Sem vencimento</>
  return (
    <>
      {formatDate(usage.effectiveEndDate)}
      {usage.endDateInherited && <span className="text-muted-foreground"> (herdada do pacote)</span>}
    </>
  )
}

/** FR-035: what stops working if the package is not renewed — each child, who uses it and what is free. */
function PackageChildren({ children }: { children: LicenseDetail['children'] }) {
  if (children.length === 0) return <p className="text-muted-foreground text-sm">Nenhuma licença neste pacote.</p>

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Licença</TableHead>
          <TableHead>Validade efetiva</TableHead>
          <TableHead>Quem usa</TableHead>
          <TableHead>Livres</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {children.map(({ license: child, openGrants }) => (
          <TableRow key={child.id}>
            <TableCell>
              <Link className="underline" to={`/licencas/${child.id}`}>
                {child.name}
              </Link>
              {!child.isActive && (
                <Badge variant="secondary" className="ml-2">
                  Desativada
                </Badge>
              )}
              {child.usage.overAllocated && (
                <Badge variant="destructive" className="ml-2">
                  Sobrealocada
                </Badge>
              )}
            </TableCell>
            <TableCell>
              <EffectiveEndDate usage={child.usage} />
            </TableCell>
            <TableCell>
              {openGrants.length === 0 ? (
                dash
              ) : (
                <ul className="space-y-1">
                  {openGrants.map((g) => (
                    <li key={g.id}>
                      <GrantTargetLink grant={g} /> desde {formatDate(g.startDate)}
                    </li>
                  ))}
                </ul>
              )}
            </TableCell>
            <TableCell>{child.metric === 'shared' ? dash : (child.usage.available ?? dash)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}

interface GrantTableProps {
  grants: LicenseGrant[]
  showUnits: boolean
  closed?: boolean
  empty: string
  actions?: (grant: LicenseGrant) => ReactNode
}

export function GrantTable({ grants, showUnits, closed = false, empty, actions }: GrantTableProps) {
  if (grants.length === 0) return <p className="text-muted-foreground text-sm">{empty}</p>

  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Alvo</TableHead>
          {showUnits && <TableHead>Cores</TableHead>}
          <TableHead>Início</TableHead>
          {closed && <TableHead>Fim</TableHead>}
          {closed && <TableHead>Motivo</TableHead>}
          <TableHead>Registro</TableHead>
          {actions && <TableHead />}
        </TableRow>
      </TableHeader>
      <TableBody>
        {grants.map((g) => (
          <TableRow key={g.id}>
            <TableCell>
              <GrantTargetLink grant={g} />
              {g.source === 'entra' && (
                <Badge variant="outline" className="ml-2">
                  Entra ID
                </Badge>
              )}
            </TableCell>
            {showUnits && <TableCell>{g.units ?? dash}</TableCell>}
            <TableCell>{formatDate(g.startDate)}</TableCell>
            {closed && <TableCell>{g.endDate ? formatDate(g.endDate) : dash}</TableCell>}
            {closed && (
              <TableCell>
                {g.endReason ? grantEndReasonLabels[g.endReason] : dash}
                {g.note && <span className="text-muted-foreground block text-xs">{g.note}</span>}
              </TableCell>
            )}
            <TableCell className="text-muted-foreground text-xs">
              {g.createdBy} em {formatDateTime(g.createdAt)}
              {g.closedBy && g.closedAt && (
                <span className="block">
                  encerrada por {g.closedBy} em {formatDateTime(g.closedAt)}
                </span>
              )}
            </TableCell>
            {actions && <TableCell>{actions(g)}</TableCell>}
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}
