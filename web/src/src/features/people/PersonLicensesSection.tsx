import { Link } from 'react-router-dom'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { usePersonLicenses, type LicenseGrant } from '@/features/licenses/api'
import { GrantTargetLink } from '@/features/licenses/LicenseDetailPage'
import { formatDate, grantEndReasonLabels } from '@/lib/format'

function LicenseLink({ grant }: { grant: LicenseGrant }) {
  return (
    <Link className="font-medium underline" to={`/licencas/${grant.licenseId}`}>
      {grant.licenseName}
    </Link>
  )
}

/** Licenses granted to the person, past grants and the licenses the person holds (FR-036). */
export function PersonLicensesSection({ personId }: { personId: number }) {
  const licenses = usePersonLicenses(personId)

  if (licenses.isPending) return <p className="text-muted-foreground text-sm">Carregando licenças…</p>
  if (licenses.isError) return <p className="text-sm">Não foi possível carregar as licenças.</p>

  const { open, past, held } = licenses.data

  return (
    <Card>
      <CardHeader>
        <CardTitle className="text-base">Licenças</CardTitle>
      </CardHeader>
      <CardContent className="space-y-4 text-sm">
        <div>
          <p className="font-medium">Licenças concedidas</p>
          {open.length === 0 ? (
            <p className="text-muted-foreground">Nenhuma licença concedida a esta pessoa.</p>
          ) : (
            <ul className="list-disc pl-5">
              {open.map((g) => (
                <li key={g.id}>
                  <LicenseLink grant={g} /> desde {formatDate(g.startDate)}
                  {g.source === 'entra' && <span className="text-muted-foreground"> (Entra ID)</span>}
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

        {held.length > 0 && (
          <div>
            <p className="font-medium">Titular de</p>
            <ul className="list-disc pl-5">
              {held.map(({ license, openGrants }) => (
                <li key={license.id}>
                  <Link className="font-medium underline" to={`/licencas/${license.id}`}>
                    {license.name}
                  </Link>
                  {openGrants.length === 0 ? (
                    <span className="text-muted-foreground"> — sem concessões abertas</span>
                  ) : (
                    <>
                      {' '}— usada por{' '}
                      {openGrants.map((g, index) => (
                        <span key={g.id}>
                          {index > 0 && ', '}
                          <GrantTargetLink grant={g} />
                        </span>
                      ))}
                    </>
                  )}
                </li>
              ))}
            </ul>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
