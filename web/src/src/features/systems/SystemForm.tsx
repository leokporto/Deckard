import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { blankToNull, showApiError } from '@/lib/forms'
import { useCreateSystem, useUpdateSystem, type AccessSystemDetail, type SystemRequest } from './api'

// Same rules as the API validators (AccessValidators.cs).
const schema = z.object({
  name: z.string().trim().min(1, 'O nome é obrigatório.').max(200, 'Use até 200 caracteres.'),
  description: z.string().max(500, 'Use até 500 caracteres.'),
  notes: z.string().max(2000, 'Use até 2000 caracteres.'),
})
type FormValues = z.infer<typeof schema>

function toValues(system?: AccessSystemDetail): FormValues {
  return { name: system?.name ?? '', description: system?.description ?? '', notes: system?.notes ?? '' }
}

function toRequest(values: FormValues): SystemRequest {
  return { name: values.name.trim(), description: blankToNull(values.description), notes: blankToNull(values.notes) }
}

interface SystemFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** Editing when present; creating otherwise. */
  system?: AccessSystemDetail
}

export function SystemFormDialog({ open, onOpenChange, system }: SystemFormDialogProps) {
  const navigate = useNavigate()
  const create = useCreateSystem()
  const update = useUpdateSystem(system?.id ?? 0)
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toValues(system) })

  useEffect(() => {
    if (open) form.reset(toValues(system))
  }, [open, system, form])

  async function onSubmit(values: FormValues) {
    try {
      if (system) {
        await update.mutateAsync(toRequest(values))
        toast.success('Sistema atualizado.')
        onOpenChange(false)
      } else {
        const created = await create.mutateAsync(toRequest(values))
        toast.success('Sistema cadastrado.')
        onOpenChange(false)
        navigate(`/sistemas/${created.id}`)
      }
    } catch (error) {
      showApiError(error, form.setError)
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{system ? 'Editar sistema' : 'Novo sistema'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-3">
            <FormField
              control={form.control}
              name="name"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Nome</FormLabel>
                  <FormControl>
                    <Input {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <FormField
              control={form.control}
              name="description"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Descrição</FormLabel>
                  <FormControl>
                    <Input {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <FormField
              control={form.control}
              name="notes"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Observações</FormLabel>
                  <FormControl>
                    <Textarea {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
                Cancelar
              </Button>
              <Button type="submit" disabled={create.isPending || update.isPending}>
                Salvar
              </Button>
            </DialogFooter>
          </form>
        </Form>
      </DialogContent>
    </Dialog>
  )
}
