import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { offboardingTaskKindLabels, todayInSaoPaulo } from '@/lib/format'
import { blankToNull, showApiError } from '@/lib/forms'
import { missingItemsOf, useCompleteOffboarding, useRefreshChecklist, type MissingItems, type OffboardingDetail } from './api'

/** The pending tasks and the items without a task of a refused "Desligar". */
export function MissingList({ missing }: { missing: MissingItems }) {
  return (
    <div role="alert" className="space-y-2 text-sm">
      {missing.pendingTasks.length > 0 && (
        <div>
          <p className="font-medium">Tarefas pendentes</p>
          <ul className="list-disc pl-5">
            {missing.pendingTasks.map((t) => (
              <li key={t.id}>
                {offboardingTaskKindLabels[t.kind]} — {t.item.label}
              </li>
            ))}
          </ul>
        </div>
      )}
      {missing.itemsWithoutTask.length > 0 && (
        <div>
          <p className="font-medium">Itens sem tarefa</p>
          <ul className="list-disc pl-5">
            {missing.itemsWithoutTask.map((i) => (
              <li key={`${i.kind}-${i.item.id}`}>
                {offboardingTaskKindLabels[i.kind]} — {i.item.label}
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}

interface CompleteDialogProps {
  offboarding: OffboardingDetail
  open: boolean
  onClose: () => void
}

export function CompleteDialog({ offboarding, open, onClose }: CompleteDialogProps) {
  return (
    <Dialog open={open} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{open && <CompleteForm offboarding={offboarding} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function CompleteForm({ offboarding, onClose }: { offboarding: OffboardingDetail; onClose: () => void }) {
  const navigate = useNavigate()
  const complete = useCompleteOffboarding()
  const refresh = useRefreshChecklist()
  const today = todayInSaoPaulo()
  const [date, setDate] = useState(today)
  const [missing, setMissing] = useState<MissingItems | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (date > today) {
      toast.error('A data efetiva do desligamento não pode estar no futuro.')
      return
    }
    setMissing(null)
    try {
      await complete.mutateAsync({ offboardingId: offboarding.id, effectiveDate: blankToNull(date) })
      toast.success('Desligamento concluído.')
      onClose()
      navigate(`/pessoas/${offboarding.person.id}`)
    } catch (error) {
      const items = missingItemsOf(error)
      if (items) setMissing(items)
      else showApiError(error)
    }
  }

  async function refreshChecklist() {
    try {
      await refresh.mutateAsync(offboarding.id)
      toast.success('Checklist atualizado.')
      onClose()
    } catch (error) {
      showApiError(error)
    }
  }

  return (
    <form onSubmit={submit} className="space-y-3">
      <DialogHeader>
        <DialogTitle>Desligar {offboarding.person.displayName}</DialogTitle>
        <DialogDescription>
          Numa única operação, os ativos voltam à reserva e as licenças e os acessos da pessoa são encerrados com motivo
          "desligamento". Nada é removido no Entra ID nem nos portais dos fornecedores.
        </DialogDescription>
      </DialogHeader>

      <div className="space-y-1">
        <Label htmlFor="complete-date">Data efetiva</Label>
        <Input id="complete-date" type="date" max={today} value={date} onChange={(e) => setDate(e.target.value)} />
      </div>

      {missing && (
        <>
          <MissingList missing={missing} />
          {missing.itemsWithoutTask.length > 0 && (
            <Button type="button" variant="outline" onClick={refreshChecklist} disabled={refresh.isPending}>
              Atualizar checklist
            </Button>
          )}
        </>
      )}

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onClose}>
          Cancelar
        </Button>
        <Button type="submit" variant="destructive" disabled={complete.isPending}>
          Desligar
        </Button>
      </DialogFooter>
    </form>
  )
}
