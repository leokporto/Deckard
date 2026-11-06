import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { DataTable } from '@/components/DataTable'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { selectClassName } from '@/lib/forms'
import { columnHelper } from '@/lib/table'
import { useSystems, type AccessSystemListItem } from './api'
import { SystemFormDialog } from './SystemForm'

const column = columnHelper<AccessSystemListItem>()
const columns = column.columns([
  column.accessor('name', { header: 'Nome' }),
  column.accessor('description', { header: 'Descrição', cell: (info) => info.getValue() ?? '—' }),
  column.accessor('isActive', { header: 'Situação', cell: (info) => (info.getValue() ? 'Ativo' : 'Desativado') }),
  column.accessor('openGrantCount', { header: 'Acessos abertos' }),
])

type Situation = 'active' | 'inactive' | 'all'

/** Catalog of systems people have accounts on that are not controlled licenses (FR-001, FR-008). */
export function SystemListPage() {
  const systems = useSystems()
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [situation, setSituation] = useState<Situation>('active')
  const [creating, setCreating] = useState(false)

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase()
    return (systems.data ?? []).filter(
      (s) =>
        (term === '' || s.name.toLowerCase().includes(term) || (s.description ?? '').toLowerCase().includes(term)) &&
        (situation === 'all' || s.isActive === (situation === 'active')),
    )
  }, [systems.data, search, situation])

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">Sistemas</h1>
        <RequireAdmin>
          <Button onClick={() => setCreating(true)}>Novo sistema</Button>
        </RequireAdmin>
      </div>

      <div className="flex flex-wrap gap-3">
        <Input className="max-w-xs" placeholder="Buscar por nome ou descrição" value={search} onChange={(e) => setSearch(e.target.value)} />
        <select
          aria-label="Situação"
          className={selectClassName}
          value={situation}
          onChange={(e) => setSituation(e.target.value as Situation)}
        >
          <option value="active">Ativos</option>
          <option value="inactive">Desativados</option>
          <option value="all">Todos</option>
        </select>
      </div>

      {systems.isPending ? (
        <p className="text-muted-foreground text-sm">Carregando…</p>
      ) : (
        <DataTable data={rows} columns={columns} onRowClick={(s) => navigate(`/sistemas/${s.id}`)} empty="Nenhum sistema encontrado." />
      )}

      <SystemFormDialog open={creating} onOpenChange={setCreating} />
    </div>
  )
}
