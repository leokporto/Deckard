import { useState } from 'react'
import { useParams } from 'react-router-dom'
import { toast } from 'sonner'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { formatDateTime, personSourceLabels } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { personSituation, usePerson, useSetPersonActive } from './api'
import { PersonAssetsSection } from './PersonAssetsSection'
import { PersonLicensesSection } from './PersonLicensesSection'
import { PersonFormDialog } from './PersonForm'

export function PersonDetailPage() {
  const id = Number(useParams().id)
  const person = usePerson(id)
  const setActive = useSetPersonActive(id)
  const [editing, setEditing] = useState(false)

  if (person.isPending) return <p className="text-muted-foreground text-sm">Carregando…</p>
  if (person.isError) return <p className="text-sm">Pessoa não encontrada.</p>

  const p = person.data

  async function toggleActive() {
    try {
      await setActive.mutateAsync(!p.isActive)
      toast.success(p.isActive ? 'Terceirizado desativado.' : 'Terceirizado reativado.')
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">{p.displayName}</h1>
        <RequireAdmin>
          <Button variant="outline" onClick={() => setEditing(true)}>
            Editar
          </Button>
        </RequireAdmin>
        {p.source === 'manual' && (
          <RequireAdmin>
            <Button variant="outline" onClick={toggleActive} disabled={setActive.isPending}>
              {p.isActive ? 'Desativar' : 'Reativar'}
            </Button>
          </RequireAdmin>
        )}
      </div>

      <Card>
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            Dados <Badge variant="secondary">{personSourceLabels[p.source]}</Badge>
            <Badge variant="outline">{personSituation(p)}</Badge>
          </CardTitle>
        </CardHeader>
        <CardContent>
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-muted-foreground">E-mail</dt>
            <dd>{p.email ?? '—'}</dd>
            <dt className="text-muted-foreground">Cargo</dt>
            <dd>{p.jobTitle ?? '—'}</dd>
            <dt className="text-muted-foreground">Departamento</dt>
            <dd>{p.department ?? '—'}</dd>
            <dt className="text-muted-foreground">Telefone</dt>
            <dd>{p.phone ?? '—'}</dd>
            <dt className="text-muted-foreground">Observações</dt>
            <dd className="whitespace-pre-line">{p.notes ?? '—'}</dd>
            <dt className="text-muted-foreground">Atualizado em</dt>
            <dd>{formatDateTime(p.updatedAt)}</dd>
          </dl>
        </CardContent>
      </Card>

      <PersonAssetsSection personId={p.id} />

      <PersonLicensesSection personId={p.id} />

      <PersonFormDialog open={editing} onOpenChange={setEditing} person={p} />
    </div>
  )
}
