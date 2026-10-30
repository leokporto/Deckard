import { Link } from 'react-router-dom'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { useAssetLicenses, type LicenseGrant } from '@/features/licenses/api'
import { formatDate, grantEndReasonLabels } from '@/lib/format'

function LicenseLink({ grant }: { grant: LicenseGrant }) {
  return (
    <Link className="font-medium underline" to={`/licencas/${grant.licenseId}`}>
      {grant.licenseName}
    </Link>
  )
}

/** Licenses granted to the asset and, for a hosted virtual server, the ones covered by the host (FR-037). */
export function AssetLicensesSection({ assetId }: { assetId: number }) {
  const licenses = useAssetLicenses(assetId)

  if (licenses.isPending) return <p className="text-muted-foreground text-sm">Carregando licenças…</p>
  if (licenses.isError) return <p className="text-sm">Não foi possível carregar as licenças.</p>

  const { open, past, coveredByHost } = licenses.data

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-base">Licenças</CardTitle>
      </CardHeader>
      <CardContent className="space-y-4 text-sm">
        <div>
          <p className="font-medium">Licenças concedidas</p>
          {open.length === 0 ? (
            <p className="text-muted-foreground">Nenhuma licença concedida a este ativo.</p>
          ) : (
            <ul className="list-disc pl-5">
              {open.map((g) => (
                <li key={g.id}>
                  <LicenseLink grant={g} /> desde {formatDate(g.startDate)}
                  {g.metric === 'per_core' && g.units !== null && <span> — {g.units} cores</span>}
                  {g.devTestOnly && (
                    <Badge variant="outline" className="ml-2">
                      Só dev/teste
                    </Badge>
                  )}
                </li>
              ))}
            </ul>
          )}
        </div>

        {past.length > 0 && (
          <div>
            <p className="font-medium">Concessões encerradas</p>
            <ul className="list-disc pl-5">
              {past.map((g) => (
                <li key={g.id}>
                  <LicenseLink grant={g} /> de {formatDate(g.startDate)} a {g.endDate ? formatDate(g.endDate) : '—'}
                  {g.endReason && <span className="text-muted-foreground"> — {grantEndReasonLabels[g.endReason]}</span>}
                </li>
              ))}
            </ul>
          </div>
        )}

        {coveredByHost && (
          <div>
            <p className="font-medium">
              Coberta pelo hospedeiro{' '}
              <Link className="underline" to={`/ativos/${coveredByHost.host.id}`}>
                {coveredByHost.host.assetTag}
              </Link>
            </p>
            {coveredByHost.grants.length === 0 ? (
              <p className="text-muted-foreground">O hospedeiro não tem licença por core.</p>
            ) : (
              <ul className="list-disc pl-5">
                {coveredByHost.grants.map((g) => (
                  <li key={g.id}>
                    <LicenseLink grant={g} />
                    {g.units !== null && <span> — {g.units} cores no hospedeiro</span>}
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </CardContent>
    </Card>
  )
}
