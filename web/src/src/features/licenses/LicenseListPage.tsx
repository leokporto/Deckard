import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  createColumnHelper,
  createExpandedRowModel,
  rowExpandingFeature,
  tableFeatures,
  useTable,
  type ExpandedState,
} from '@tanstack/react-table'
import { ChevronDownIcon, ChevronRightIcon } from 'lucide-react'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { RequireAdmin } from '@/features/access/RequireAdmin'
import { formatDate, licenseBillingLabels, licenseKindLabels, licenseMetricLabels } from '@/lib/format'
import { selectClassName } from '@/lib/forms'
import { useLicenses, type LicenseListItem } from './api'
import { LicenseFormDialog } from './LicenseForm'
import { buildLicenseTree, type LicenseNode } from './tree'
import { UnassignedSeats } from './UnassignedSeats'

const dash = '—'

// One level of packages (FR-034): rows expand to show the licenses of a package.
const features = tableFeatures({ rowExpandingFeature, expandedRowModel: createExpandedRowModel() })

const column = createColumnHelper<typeof features, LicenseNode>()
const license = (info: { row: { original: LicenseNode } }): LicenseListItem => info.row.original.license
const columns = column.columns([
  column.display({
    id: 'name',
    header: 'Nome',
    cell: (info) => {
      const row = info.row
      const l = license(info)
      return (
        <span className="flex flex-wrap items-center gap-2" style={{ paddingLeft: `${row.depth * 1.5}rem` }}>
          {row.getCanExpand() && (
            <Button
              variant="ghost"
              size="icon"
              className="size-6"
              aria-label={row.getIsExpanded() ? `Recolher ${l.name}` : `Expandir ${l.name}`}
              onClick={(event) => {
                event.stopPropagation()
                row.toggleExpanded()
              }}
            >
              {row.getIsExpanded() ? <ChevronDownIcon /> : <ChevronRightIcon />}
            </Button>
          )}
          {l.name}
          {l.kind === 'package' && <Badge variant="outline">{licenseKindLabels.package}</Badge>}
          {l.usage.overAllocated && <Badge variant="destructive">Sobrealocada</Badge>}
          {!l.isActive && <Badge variant="secondary">Desativada</Badge>}
          <UnassignedSeats license={l} />
        </span>
      )
    },
  }),
  column.display({ id: 'vendor', header: 'Fornecedor', cell: (info) => license(info).vendor ?? dash }),
  column.display({
    id: 'metric',
    header: 'Métrica',
    cell: (info) => {
      const metric = license(info).metric
      return metric ? licenseMetricLabels[metric] : dash
    },
  }),
  column.display({
    id: 'billing',
    header: 'Cobrança',
    cell: (info) => {
      const billing = license(info).billing
      return billing ? licenseBillingLabels[billing] : dash
    },
  }),
  column.display({ id: 'quantity', header: 'Quantidade', cell: (info) => license(info).quantity ?? dash }),
  column.display({ id: 'consumed', header: 'Consumo', cell: (info) => license(info).usage.consumed ?? dash }),
  column.display({ id: 'available', header: 'Disponível', cell: (info) => license(info).usage.available ?? dash }),
  column.display({
    id: 'effectiveEndDate',
    header: 'Validade efetiva',
    cell: (info) => {
      const date = license(info).usage.effectiveEndDate
      return date ? formatDate(date) : dash
    },
  }),
  column.display({
    id: 'nextBillingDate',
    header: 'Próxima cobrança',
    cell: (info) => {
      const date = license(info).nextBillingDate
      return date ? formatDate(date) : dash
    },
  }),
])

type ActiveFilter = 'active' | 'inactive' | 'all'

export function LicenseListPage() {
  const licenses = useLicenses()
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [active, setActive] = useState<ActiveFilter>('active')
  const [expanded, setExpanded] = useState<ExpandedState>({})
  const [creating, setCreating] = useState(false)
  const term = search.trim().toLowerCase()

  const tree = useMemo(() => {
    const matches = (l: LicenseListItem) =>
      (term === '' || (l.name + ' ' + (l.vendor ?? '')).toLowerCase().includes(term)) &&
      (active === 'all' || l.isActive === (active === 'active'))
    return buildLicenseTree(licenses.data ?? [], matches)
  }, [licenses.data, term, active])

  const table = useTable({
    features,
    columns,
    data: tree,
    getSubRows: (node) => node.children,
    getRowId: (node) => node.license.id.toString(),
    // While searching, packages open so the matching licenses show.
    state: { expanded: term === '' ? expanded : true },
    onExpandedChange: setExpanded,
  })

  const rows = table.getRowModel().rows

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <h1 className="mr-auto text-xl font-semibold">Licenças</h1>
        <RequireAdmin>
          <Button onClick={() => setCreating(true)}>Nova licença</Button>
        </RequireAdmin>
      </div>

      <div className="flex flex-wrap gap-3">
        <Input
          className="max-w-xs"
          placeholder="Buscar por nome ou fornecedor"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select aria-label="Situação" className={selectClassName} value={active} onChange={(e) => setActive(e.target.value as ActiveFilter)}>
          <option value="active">Ativas</option>
          <option value="inactive">Desativadas</option>
          <option value="all">Todas</option>
        </select>
      </div>

      {licenses.isPending ? (
        <p className="text-muted-foreground text-sm">Carregando…</p>
      ) : (
        <Table>
          <TableHeader>
            {table.getHeaderGroups().map((group) => (
              <TableRow key={group.id}>
                {group.headers.map((header) => (
                  <TableHead key={header.id}>{header.isPlaceholder ? null : <table.FlexRender header={header} />}</TableHead>
                ))}
              </TableRow>
            ))}
          </TableHeader>
          <TableBody>
            {rows.length === 0 ? (
              <TableRow>
                <TableCell colSpan={columns.length} className="text-muted-foreground text-center">
                  Nenhuma licença encontrada.
                </TableCell>
              </TableRow>
            ) : (
              rows.map((row) => (
                <TableRow key={row.id} className="cursor-pointer" onClick={() => navigate(`/licencas/${row.original.license.id}`)}>
                  {row.getAllCells().map((cell) => (
                    <TableCell key={cell.id}>
                      <table.FlexRender cell={cell} />
                    </TableCell>
                  ))}
                </TableRow>
              ))
            )}
          </TableBody>
        </Table>
      )}

      <LicenseFormDialog open={creating} onOpenChange={setCreating} />
    </div>
  )
}
