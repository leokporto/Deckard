import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { DataTable } from '@/components/DataTable'
import { columnHelper } from '@/lib/table'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { formatDate, personSourceLabels, type PersonSource } from '@/lib/format'
import { selectClassName } from '@/lib/forms'
import { personSituation, usePeople, type PersonListItem } from './api'
import { PersonFormDialog } from './PersonForm'
import { SyncButton } from './SyncButton'

type Situation = 'all' | 'Habilitada' | 'Desabilitada' | 'Ativa' | 'Desativada'

// Independent of the Entra situation: "desligada no Deckard" is a Deckard decision (FR-028, FR-032).
type OffboardingFilter = 'all' | 'offboarded' | 'open' | 'none'

function offboardingSituation(person: PersonListItem): string {
  if (person.offboardedOn) return `Desligada em ${formatDate(person.offboardedOn)}`
  return person.hasOpenOffboarding ? 'Desligamento aberto' : '—'
}

function matchesOffboarding(person: PersonListItem, filter: OffboardingFilter): boolean {
  if (filter === 'offboarded') return person.offboardedOn !== null
  if (filter === 'open') return person.hasOpenOffboarding
  if (filter === 'none') return person.offboardedOn === null && !person.hasOpenOffboarding
  return true
}

const column = columnHelper<PersonListItem>()
const columns = column.columns([
  column.accessor('displayName', { header: 'Nome' }),
  column.accessor('email', { header: 'E-mail', cell: (info) => info.getValue() ?? '—' }),
  column.accessor('jobTitle', { header: 'Cargo', cell: (info) => info.getValue() ?? '—' }),
  column.accessor('department', { header: 'Departamento', cell: (info) => info.getValue() ?? '—' }),
  column.accessor('source', { header: 'Origem', cell: (info) => personSourceLabels[info.getValue()] }),
  column.display({ id: 'situation', header: 'Situação', cell: (info) => personSituation(info.row.original) }),
  column.display({ id: 'offboarding', header: 'Desligamento', cell: (info) => offboardingSituation(info.row.original) }),
  column.accessor('openAssetCount', { header: 'Ativos em uso' }),
])

export function PeopleListPage() {
  const people = usePeople()
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [source, setSource] = useState<PersonSource | 'all'>('all')
  const [situation, setSituation] = useState<Situation>('all')
  const [offboarding, setOffboarding] = useState<OffboardingFilter>('all')
  const [creating, setCreating] = useState(false)

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase()
    return (people.data ?? []).filter(
      (p) =>
        (term === '' || p.displayName.toLowerCase().includes(term) || (p.email ?? '').toLowerCase().includes(term)) &&
        (source === 'all' || p.source === source) &&
        (situation === 'all' || personSituation(p) === situation) &&
        matchesOffboarding(p, offboarding),
    )
  }, [people.data, search, source, situation, offboarding])

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">Pessoas</h1>
        <SyncButton />
        <RequireAdmin>
          <Button onClick={() => setCreating(true)}>Novo terceirizado</Button>
        </RequireAdmin>
      </div>

      <div className="flex flex-wrap gap-3">
        <Input
          className="max-w-xs"
          placeholder="Buscar por nome ou e-mail"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select
          aria-label="Origem"
          className={selectClassName}
          value={source}
          onChange={(e) => setSource(e.target.value as PersonSource | 'all')}
        >
          <option value="all">Todas as origens</option>
          <option value="entra">Entra ID</option>
          <option value="manual">Manual</option>
        </select>
        <select
          aria-label="Situação"
          className={selectClassName}
          value={situation}
          onChange={(e) => setSituation(e.target.value as Situation)}
        >
          <option value="all">Todas as situações</option>
          <option value="Habilitada">Habilitada</option>
          <option value="Desabilitada">Desabilitada</option>
          <option value="Ativa">Ativa</option>
          <option value="Desativada">Desativada</option>
        </select>
        <select
          aria-label="Desligamento"
          className={selectClassName}
          value={offboarding}
          onChange={(e) => setOffboarding(e.target.value as OffboardingFilter)}
        >
          <option value="all">Todos os desligamentos</option>
          <option value="offboarded">Desligadas</option>
          <option value="open">Com desligamento aberto</option>
          <option value="none">Ativas no Deckard</option>
        </select>
      </div>

      {people.isPending ? (
        <p className="text-muted-foreground text-sm">Carregando…</p>
      ) : (
        <DataTable
          data={rows}
          columns={columns}
          onRowClick={(p) => navigate(`/pessoas/${p.id}`)}
          empty="Nenhuma pessoa encontrada."
        />
      )}

      <PersonFormDialog open={creating} onOpenChange={setCreating} />
    </div>
  )
}
