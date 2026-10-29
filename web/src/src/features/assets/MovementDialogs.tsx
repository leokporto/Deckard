import { useState, type FormEvent } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { usePeople } from '@/features/people/api'
import { assetStatusLabels, todayInSaoPaulo, type AssetStatus } from '@/lib/format'
import { blankToNull, selectClassName, showApiError } from '@/lib/forms'
import { useMovement, type AssetDetail, type Movement } from './api'
import { allowedStatusTargets } from './rules'

export type MovementKind = 'assign' | 'transfer' | 'return' | 'status' | 'correction' | 'past'

const titles: Record<MovementKind, string> = {
  assign: 'Entregar ativo',
  transfer: 'Transferir ativo',
  return: 'Registrar devolução',
  status: 'Alterar estado',
  correction: 'Corrigir lançamento',
  past: 'Registrar período anterior',
}

const returnTargets: AssetStatus[] = ['in_stock', 'in_repair', 'retired', 'lost']

interface MovementDialogProps {
  asset: AssetDetail
  kind: MovementKind | null
  onClose: () => void
}

export function MovementDialog({ asset, kind, onClose }: MovementDialogProps) {
  return (
    <Dialog open={kind !== null} onOpenChange={(open) => !open && onClose()}>
      <DialogContent>{kind && <MovementForm key={kind} asset={asset} kind={kind} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function MovementForm({ asset, kind, onClose }: { asset: AssetDetail; kind: MovementKind; onClose: () => void }) {
  const movement = useMovement(asset.id)
  const people = usePeople()
  const statusTargets = allowedStatusTargets(asset.status, asset.currentHolder !== null)
  const [personId, setPersonId] = useState('')
  const [date, setDate] = useState(todayInSaoPaulo())
  const [startDate, setStartDate] = useState('')
  const [endDate, setEndDate] = useState('')
  const [target, setTarget] = useState<AssetStatus>(kind === 'status' ? (statusTargets[0] ?? 'in_stock') : 'in_stock')
  const [note, setNote] = useState('')

  const needsPerson = kind === 'assign' || kind === 'transfer' || kind === 'past'
  // Only active people can receive an asset; a past period may name anyone.
  const candidates = (people.data ?? []).filter(
    (p) => (kind === 'past' || p.isActive) && p.id !== asset.currentHolder?.personId,
  )

  function build(): Movement | null {
    const effectiveDate = blankToNull(date)
    const trimmedNote = blankToNull(note)
    switch (kind) {
      case 'assign':
      case 'transfer':
        return personId ? { action: kind, body: { personId: Number(personId), effectiveDate, note: trimmedNote } } : null
      case 'return':
        return { action: 'return', body: { targetStatus: target, effectiveDate, note: trimmedNote } }
      case 'status':
        return { action: 'status', body: { status: target, effectiveDate, note: trimmedNote } }
      case 'correction':
        return trimmedNote ? { action: 'correction', body: { note: trimmedNote } } : null
      case 'past':
        return personId && startDate && endDate
          ? { action: 'past-assignments', body: { personId: Number(personId), startDate, endDate, note: trimmedNote } }
          : null
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    const request = build()
    if (!request) {
      toast.error('Preencha os campos obrigatórios.')
      return
    }
    try {
      await movement.mutateAsync(request)
      toast.success('Movimentação registrada.')
      onClose()
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <DialogHeader>
        <DialogTitle>
          {titles[kind]} — {asset.assetTag}
        </DialogTitle>
        {kind === 'correction' && (
          <DialogDescription>
            O lançamento atual fica no histórico marcado como correção e o ativo volta para "Em reserva".
          </DialogDescription>
        )}
      </DialogHeader>

      {needsPerson && (
        <div className="space-y-1">
          <Label htmlFor="movement-person">Pessoa</Label>
          <select id="movement-person" className={`${selectClassName} w-full`} value={personId} onChange={(e) => setPersonId(e.target.value)}>
            <option value="">Selecione…</option>
            {candidates.map((p) => (
              <option key={p.id} value={p.id}>
                {p.displayName}
              </option>
            ))}
          </select>
        </div>
      )}

      {(kind === 'return' || kind === 'status') && (
        <div className="space-y-1">
          <Label htmlFor="movement-status">{kind === 'return' ? 'Estado após a devolução' : 'Novo estado'}</Label>
          <select
            id="movement-status"
            className={`${selectClassName} w-full`}
            value={target}
            onChange={(e) => setTarget(e.target.value as AssetStatus)}
          >
            {(kind === 'return' ? returnTargets : statusTargets).map((s) => (
              <option key={s} value={s}>
                {assetStatusLabels[s]}
              </option>
            ))}
          </select>
        </div>
      )}

      {kind === 'past' ? (
        <div className="grid grid-cols-2 gap-3">
          <div className="space-y-1">
            <Label htmlFor="movement-start">Início</Label>
            <Input id="movement-start" type="date" value={startDate} onChange={(e) => setStartDate(e.target.value)} />
          </div>
          <div className="space-y-1">
            <Label htmlFor="movement-end">Fim</Label>
            <Input id="movement-end" type="date" value={endDate} onChange={(e) => setEndDate(e.target.value)} />
          </div>
        </div>
      ) : (
        kind !== 'correction' && (
          <div className="space-y-1">
            <Label htmlFor="movement-date">Data efetiva</Label>
            <Input id="movement-date" type="date" value={date} max={todayInSaoPaulo()} onChange={(e) => setDate(e.target.value)} />
          </div>
        )
      )}

      <div className="space-y-1">
        <Label htmlFor="movement-note">{kind === 'correction' ? 'Motivo da correção (obrigatório)' : 'Observação'}</Label>
        <Textarea id="movement-note" value={note} onChange={(e) => setNote(e.target.value)} />
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancelar
        </Button>
        {/* Disabled while pending: the first request after the database pauses can take a minute (FR-033). */}
        <Button type="submit" disabled={movement.isPending}>
          Confirmar
        </Button>
      </DialogFooter>
    </form>
  )
}
