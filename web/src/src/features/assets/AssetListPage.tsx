import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { DataTable } from '@/components/DataTable'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { assetStatusLabels, assetTypeLabels, type AssetStatus, type AssetType } from '@/lib/format'
import { selectClassName } from '@/lib/forms'
import { columnHelper } from '@/lib/table'
import { useAssets, type AssetListItem } from './api'
import { AssetFormDialog } from './AssetForm'

const column = columnHelper<AssetListItem>()
const columns = column.columns([
  column.accessor('assetTag', { header: 'Etiqueta' }),
  column.accessor('type', { header: 'Tipo', cell: (info) => assetTypeLabels[info.getValue()] }),
  column.accessor('status', { header: 'Estado', cell: (info) => assetStatusLabels[info.getValue()] }),
  column.display({
    id: 'model',
    header: 'Fabricante/Modelo',
    cell: (info) => [info.row.original.manufacturer, info.row.original.model].filter(Boolean).join(' ') || '—',
  }),
  column.accessor('serialNumber', { header: 'Nº de série', cell: (info) => info.getValue() ?? '—' }),
  column.display({ id: 'holder', header: 'Detentor atual', cell: (info) => info.row.original.currentHolder?.displayName ?? '—' }),
])

export function AssetListPage() {
  const assets = useAssets()
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [type, setType] = useState<AssetType | 'all'>('all')
  const [status, setStatus] = useState<AssetStatus | 'all'>('all')
  const [creating, setCreating] = useState(false)

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase()
    const matches = (value: string | null | undefined) => (value ?? '').toLowerCase().includes(term)
    return (assets.data ?? []).filter(
      (a) =>
        (term === '' || matches(a.assetTag) || matches(a.serialNumber) || matches(a.model) || matches(a.currentHolder?.displayName)) &&
        (type === 'all' || a.type === type) &&
        (status === 'all' || a.status === status),
    )
  }, [assets.data, search, type, status])

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">Ativos</h1>
        <RequireAdmin>
          <Button onClick={() => setCreating(true)}>Novo ativo</Button>
        </RequireAdmin>
      </div>

      <div className="flex flex-wrap gap-3">
        <Input
          className="max-w-xs"
          placeholder="Buscar por etiqueta, série, modelo ou detentor"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select aria-label="Tipo" className={selectClassName} value={type} onChange={(e) => setType(e.target.value as AssetType | 'all')}>
          <option value="all">Todos os tipos</option>
          {Object.entries(assetTypeLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
        <select
          aria-label="Estado"
          className={selectClassName}
          value={status}
          onChange={(e) => setStatus(e.target.value as AssetStatus | 'all')}
        >
          <option value="all">Todos os estados</option>
          {Object.entries(assetStatusLabels).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
      </div>

      {assets.isPending ? (
        <p className="text-muted-foreground text-sm">Carregando…</p>
      ) : (
        <DataTable data={rows} columns={columns} onRowClick={(a) => navigate(`/ativos/${a.id}`)} empty="Nenhum ativo encontrado." />
      )}

      <AssetFormDialog open={creating} onOpenChange={setCreating} />
    </div>
  )
}
