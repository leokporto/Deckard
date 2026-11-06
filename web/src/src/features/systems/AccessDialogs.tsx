import { useState, type FormEvent } from 'react'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { usePeople } from '@/features/people/api'
import { todayInSaoPaulo } from '@/lib/format'
import { blankToNull, selectClassName, showApiError } from '@/lib/forms'
import { useCorrectAccess, useGrantAccess, useRevokeAccess, useSystems, type AccessGrant } from './api'

interface GrantAccessDialogProps {
  open: boolean
  onClose: () => void
  /** Fixes the person (person screen) or the system (system screen); the other one is chosen. */
  personId?: number
  systemId?: number
}

export function GrantAccessDialog({ open, onClose, personId, systemId }: GrantAccessDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{open && <GrantAccessForm onClose={onClose} personId={personId} systemId={systemId} />}</DialogContent>
    </Dialog>
  )
}

function GrantAccessForm({ onClose, personId, systemId }: Omit<GrantAccessDialogProps, 'open'>) {
  const grant = useGrantAccess()
  const systems = useSystems()
  const people = usePeople()
  const [selectedSystem, setSelectedSystem] = useState(systemId?.toString() ?? '')
  const [selectedPerson, setSelectedPerson] = useState(personId?.toString() ?? '')
  const [account, setAccount] = useState('')
  const [date, setDate] = useState(todayInSaoPaulo())
  const [note, setNote] = useState('')

  // Only active systems receive accesses; neither a deactivated manual person nor an offboarded one is offered (FR-007, FR-030).
  const systemOptions = (systems.data ?? []).filter((s) => s.isActive)
  const personOptions = (people.data ?? []).filter((p) => (p.isActive || p.source === 'entra') && p.offboardedOn === null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (selectedSystem === '' || selectedPerson === '' || account.trim() === '') {
      toast.error('Preencha os campos obrigatórios.')
      return
    }
    try {
      await grant.mutateAsync({
        systemId: Number(selectedSystem),
        personId: Number(selectedPerson),
        account: account.trim(),
        startDate: blankToNull(date),
        note: blankToNull(note),
      })
      toast.success('Acesso concedido.')
      onClose()
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <DialogHeader>
        <DialogTitle>Conceder acesso</DialogTitle>
      </DialogHeader>

      {systemId === undefined && (
        <div className="space-y-1">
          <Label htmlFor="access-system">Sistema</Label>
          <select
            id="access-system"
            className={`${selectClassName} w-full`}
            value={selectedSystem}
            onChange={(e) => setSelectedSystem(e.target.value)}
          >
            <option value="">Selecione…</option>
            {systemOptions.map((s) => (
              <option key={s.id} value={s.id}>
                {s.name}
              </option>
            ))}
          </select>
        </div>
      )}

      {personId === undefined && (
        <div className="space-y-1">
          <Label htmlFor="access-person">Pessoa</Label>
          <select
            id="access-person"
            className={`${selectClassName} w-full`}
            value={selectedPerson}
            onChange={(e) => setSelectedPerson(e.target.value)}
          >
            <option value="">Selecione…</option>
            {personOptions.map((p) => (
              <option key={p.id} value={p.id}>
                {p.displayName}
              </option>
            ))}
          </select>
        </div>
      )}

      <div className="space-y-1">
        <Label htmlFor="access-account">Conta</Label>
        <Input id="access-account" maxLength={200} value={account} onChange={(e) => setAccount(e.target.value)} />
      </div>

      <div className="space-y-1">
        <Label htmlFor="access-date">Início</Label>
        <Input id="access-date" type="date" max={todayInSaoPaulo()} value={date} onChange={(e) => setDate(e.target.value)} />
      </div>

      <div className="space-y-1">
        <Label htmlFor="access-note">Observação</Label>
        <Textarea id="access-note" value={note} onChange={(e) => setNote(e.target.value)} />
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

export type CloseAccessMode = 'revoke' | 'correct'

interface CloseAccessDialogProps {
  grant: AccessGrant | null
  mode: CloseAccessMode
  onClose: () => void
}

/** Revokes an access or records it as a correction; either way it stays in the history. */
export function CloseAccessDialog({ grant, mode, onClose }: CloseAccessDialogProps) {
  return (
    <Dialog open={grant !== null} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{grant && <CloseAccessForm key={`${mode}-${grant.id}`} grant={grant} mode={mode} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function CloseAccessForm({ grant, mode, onClose }: { grant: AccessGrant; mode: CloseAccessMode; onClose: () => void }) {
  const revoke = useRevokeAccess()
  const correct = useCorrectAccess()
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
      if (mode === 'revoke') {
        await revoke.mutateAsync({ grantId: grant.id, endDate: blankToNull(date), note: trimmedNote })
        toast.success('Acesso revogado.')
      } else {
        await correct.mutateAsync({ grantId: grant.id, note: trimmedNote ?? '' })
        toast.success('Acesso corrigido.')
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
          {mode === 'revoke' ? 'Revogar acesso' : 'Corrigir acesso'} — {grant.system.name} · {grant.account}
        </DialogTitle>
        {mode === 'correct' && (
          <DialogDescription>O acesso fica no histórico marcado como correção e deixa de contar como uso.</DialogDescription>
        )}
      </DialogHeader>

      {mode === 'revoke' && (
        <div className="space-y-1">
          <Label htmlFor="close-access-date">Data de fim</Label>
          <Input id="close-access-date" type="date" max={todayInSaoPaulo()} value={date} onChange={(e) => setDate(e.target.value)} />
        </div>
      )}

      <div className="space-y-1">
        <Label htmlFor="close-access-note">{mode === 'correct' ? 'Observação (obrigatória)' : 'Observação'}</Label>
        <Textarea id="close-access-note" value={note} onChange={(e) => setNote(e.target.value)} />
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancelar
        </Button>
        <Button type="submit" disabled={revoke.isPending || correct.isPending}>
          {mode === 'revoke' ? 'Revogar' : 'Corrigir'}
        </Button>
      </DialogFooter>
    </form>
  )
}
