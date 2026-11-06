import { useState, type FormEvent } from 'react'
import { useQuery } from '@tanstack/react-query'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { assetKeys, useAssets, type AssetDetail } from '@/features/assets/api'
import { usePeople } from '@/features/people/api'
import { apiFetch } from '@/lib/api'
import { todayInSaoPaulo } from '@/lib/format'
import { blankToNull, selectClassName, showApiError } from '@/lib/forms'
import { useCorrectGrant, useEndGrant, useGrantLicense, type LicenseDetail, type LicenseGrant } from './api'
import { targetKindsFor, type TargetKind } from './rules'

interface GrantDialogProps {
  license: LicenseDetail
  open: boolean
  onClose: () => void
}

export function GrantDialog({ license, open, onClose }: GrantDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{open && <GrantForm license={license} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function GrantForm({ license, onClose }: { license: LicenseDetail; onClose: () => void }) {
  const grant = useGrantLicense(license.id)
  const people = usePeople()
  const assets = useAssets()
  const kinds = targetKindsFor(license.metric)
  const perCore = license.metric === 'per_core'
  const [kind, setKind] = useState<TargetKind>(kinds[0] ?? 'person')
  const [targetId, setTargetId] = useState('')
  const [units, setUnits] = useState('')
  const [unitsEdited, setUnitsEdited] = useState(false)
  const [date, setDate] = useState(todayInSaoPaulo())
  const [note, setNote] = useState('')

  // The asset's registered cores are suggested for a per-core grant (FR-013); the Admin may change them.
  const selectedAsset = useQuery({
    queryKey: assetKeys.detail(Number(targetId)),
    queryFn: () => apiFetch<AssetDetail>(`/api/assets/${targetId}`),
    enabled: perCore && kind === 'asset' && targetId !== '',
  })
  const suggestedCores = selectedAsset.data?.cpuCores?.toString() ?? ''
  const unitsValue = unitsEdited ? units : suggestedCores

  // An offboarded person receives no license (FR-030).
  const personCandidates = (people.data ?? []).filter((p) => p.isActive && p.offboardedOn === null)
  const assetCandidates = (assets.data ?? []).filter((a) => a.status !== 'retired' && a.status !== 'lost')

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (targetId === '' || (perCore && unitsValue === '')) {
      toast.error('Preencha os campos obrigatórios.')
      return
    }
    try {
      await grant.mutateAsync({
        personId: kind === 'person' ? Number(targetId) : null,
        assetId: kind === 'asset' ? Number(targetId) : null,
        units: perCore ? Number(unitsValue) : null,
        startDate: blankToNull(date),
        note: blankToNull(note),
      })
      toast.success('Licença concedida.')
      onClose()
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <DialogHeader>
        <DialogTitle>Conceder — {license.name}</DialogTitle>
      </DialogHeader>

      {kinds.length > 1 && (
        <div className="space-y-1">
          <Label htmlFor="grant-kind">Conceder a</Label>
          <select
            id="grant-kind"
            className={`${selectClassName} w-full`}
            value={kind}
            onChange={(e) => {
              setKind(e.target.value as TargetKind)
              setTargetId('')
            }}
          >
            <option value="person">Pessoa</option>
            <option value="asset">Ativo</option>
          </select>
        </div>
      )}

      <div className="space-y-1">
        <Label htmlFor="grant-target">{kind === 'person' ? 'Pessoa' : 'Ativo'}</Label>
        <select
          id="grant-target"
          className={`${selectClassName} w-full`}
          value={targetId}
          onChange={(e) => {
            setTargetId(e.target.value)
            setUnitsEdited(false)
          }}
        >
          <option value="">Selecione…</option>
          {kind === 'person'
            ? personCandidates.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.displayName}
                </option>
              ))
            : assetCandidates.map((a) => (
                <option key={a.id} value={a.id}>
                  {a.assetTag}
                </option>
              ))}
        </select>
      </div>

      {perCore && (
        <div className="space-y-1">
          <Label htmlFor="grant-units">Cores</Label>
          <Input
            id="grant-units"
            type="number"
            min={1}
            value={unitsValue}
            onChange={(e) => {
              setUnits(e.target.value)
              setUnitsEdited(true)
            }}
          />
        </div>
      )}

      <div className="space-y-1">
        <Label htmlFor="grant-date">Início</Label>
        <Input id="grant-date" type="date" max={todayInSaoPaulo()} value={date} onChange={(e) => setDate(e.target.value)} />
      </div>

      <div className="space-y-1">
        <Label htmlFor="grant-note">Observação</Label>
        <Textarea id="grant-note" value={note} onChange={(e) => setNote(e.target.value)} />
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancelar
        </Button>
        <Button type="submit" disabled={grant.isPending}>
          Conceder
        </Button>
      </DialogFooter>
    </form>
  )
}

export type CloseGrantMode = 'end' | 'correct'

interface CloseGrantDialogProps {
  grant: LicenseGrant | null
  mode: CloseGrantMode
  onClose: () => void
}

/** Ends a grant ("removal") or records it as a correction; either way it stays in the history. */
export function CloseGrantDialog({ grant, mode, onClose }: CloseGrantDialogProps) {
  return (
    <Dialog open={grant !== null} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{grant && <CloseGrantForm key={`${mode}-${grant.id}`} grant={grant} mode={mode} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function CloseGrantForm({ grant, mode, onClose }: { grant: LicenseGrant; mode: CloseGrantMode; onClose: () => void }) {
  const end = useEndGrant()
  const correct = useCorrectGrant()
  const [date, setDate] = useState(todayInSaoPaulo())
  const [note, setNote] = useState('')

  async function submit(event: FormEvent) {
    event.preventDefault()
    const trimmedNote = blankToNull(note)
    if (mode === 'correct' && !trimmedNote) {
      toast.error('Explique a correção.')
      return
    }
    try {
      if (mode === 'end') {
        await end.mutateAsync({ grantId: grant.id, endDate: blankToNull(date), note: trimmedNote })
        toast.success('Concessão encerrada.')
      } else {
        await correct.mutateAsync({ grantId: grant.id, note: trimmedNote ?? '' })
        toast.success('Concessão corrigida.')
      }
      onClose()
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <DialogHeader>
        <DialogTitle>
          {mode === 'end' ? 'Encerrar concessão' : 'Corrigir concessão'} — {grant.target.name}
        </DialogTitle>
        {mode === 'correct' && (
          <DialogDescription>
            A concessão fica no histórico marcada como correção e deixa de contar no consumo.
          </DialogDescription>
        )}
      </DialogHeader>

      {mode === 'end' && (
        <div className="space-y-1">
          <Label htmlFor="close-date">Data de fim</Label>
          <Input id="close-date" type="date" max={todayInSaoPaulo()} value={date} onChange={(e) => setDate(e.target.value)} />
        </div>
      )}

      <div className="space-y-1">
        <Label htmlFor="close-note">{mode === 'correct' ? 'Observação (obrigatória)' : 'Observação'}</Label>
        <Textarea id="close-note" value={note} onChange={(e) => setNote(e.target.value)} />
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancelar
        </Button>
        <Button type="submit" disabled={end.isPending || correct.isPending}>
          {mode === 'end' ? 'Encerrar' : 'Corrigir'}
        </Button>
      </DialogFooter>
    </form>
  )
}
