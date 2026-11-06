import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Textarea } from '@/components/ui/textarea'
import { offboardingTaskKindLabels } from '@/lib/format'
import { showApiError } from '@/lib/forms'
import { useResolveTask, type OffboardingTask } from './api'

// Same rule as ResolveTaskRequestValidator: "não se aplica" needs a justification (FR-013).
const schema = z.object({
  justification: z.string().trim().min(1, 'Informe a justificativa.').max(1000, 'Use até 1000 caracteres.'),
})
type FormValues = z.infer<typeof schema>

interface NotApplicableDialogProps {
  task: OffboardingTask | null
  onClose: () => void
}

/** Marks a task "não se aplica"; "executada" needs no dialog. */
export function NotApplicableDialog({ task, onClose }: NotApplicableDialogProps) {
  return (
    <Dialog open={task !== null} onOpenChange={(value) => !value && onClose()}>
      <DialogContent>{task && <NotApplicableForm key={task.id} task={task} onClose={onClose} />}</DialogContent>
    </Dialog>
  )
}

function NotApplicableForm({ task, onClose }: { task: OffboardingTask; onClose: () => void }) {
  const resolve = useResolveTask()
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: { justification: '' } })

  async function onSubmit(values: FormValues) {
    try {
      await resolve.mutateAsync({ taskId: task.id, status: 'not_applicable', justification: values.justification.trim() })
      toast.success('Tarefa marcada como "não se aplica".')
      onClose()
    } catch (error) {
      showApiError(error, form.setError)
    }
  }

  return (
    <Form {...form}>
      <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-3">
        <DialogHeader>
          <DialogTitle>Não se aplica</DialogTitle>
          <DialogDescription>
            {offboardingTaskKindLabels[task.kind]} — {task.item.label}
          </DialogDescription>
        </DialogHeader>
        <FormField
          control={form.control}
          name="justification"
          render={({ field }) => (
            <FormItem>
              <FormLabel>Justificativa</FormLabel>
              <FormControl>
                <Textarea {...field} placeholder="Ex.: seat reatribuído a Maria" />
              </FormControl>
              <FormMessage />
            </FormItem>
          )}
        />
        <DialogFooter>
          <Button type="button" variant="outline" onClick={onClose}>
            Cancelar
          </Button>
          <Button type="submit" disabled={resolve.isPending}>
            Confirmar
          </Button>
        </DialogFooter>
      </form>
    </Form>
  )
}
