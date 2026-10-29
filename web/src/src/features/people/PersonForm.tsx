import { useEffect } from 'react'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormDescription, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { blankToNull, showApiError } from '@/lib/forms'
import { useCreatePerson, useUpdatePerson, type PersonDetail, type PersonRequest } from './api'

// Same rules as the API validators (PersonValidators.cs).
const optional = (max: number) => z.string().max(max, `Use até ${max} caracteres.`)
const schema = z.object({
  displayName: z.string().trim().min(1, 'O nome é obrigatório.').max(200, 'Use até 200 caracteres.'),
  email: z.union([z.literal(''), z.string().trim().email('Informe um e-mail válido.').max(254, 'Use até 254 caracteres.')]),
  jobTitle: optional(200),
  department: optional(200),
  phone: optional(50),
  notes: optional(2000),
})
type FormValues = z.infer<typeof schema>

function toValues(person?: PersonDetail): FormValues {
  return {
    displayName: person?.displayName ?? '',
    email: person?.email ?? '',
    jobTitle: person?.jobTitle ?? '',
    department: person?.department ?? '',
    phone: person?.phone ?? '',
    notes: person?.notes ?? '',
  }
}

function toRequest(values: FormValues): PersonRequest {
  return {
    displayName: values.displayName.trim(),
    email: blankToNull(values.email),
    jobTitle: blankToNull(values.jobTitle),
    department: blankToNull(values.department),
    phone: blankToNull(values.phone),
    notes: blankToNull(values.notes),
  }
}

interface PersonFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** Editing when present; creating a contractor otherwise. */
  person?: PersonDetail
}

export function PersonFormDialog({ open, onOpenChange, person }: PersonFormDialogProps) {
  const navigate = useNavigate()
  const create = useCreatePerson()
  const update = useUpdatePerson(person?.id ?? 0)
  const fromEntra = person?.source === 'entra'
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toValues(person) })

  useEffect(() => {
    if (open) form.reset(toValues(person))
  }, [open, person, form])

  async function onSubmit(values: FormValues) {
    try {
      if (person) {
        await update.mutateAsync(toRequest(values))
        toast.success('Pessoa atualizada.')
        onOpenChange(false)
      } else {
        const created = await create.mutateAsync(toRequest(values))
        toast.success('Terceirizado cadastrado.')
        onOpenChange(false)
        navigate(`/pessoas/${created.id}`)
      }
    } catch (error) {
      showApiError(error, form.setError)
    }
  }

  const syncedField = (name: 'displayName' | 'email' | 'jobTitle' | 'department' | 'phone', label: string) => (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <Input {...field} readOnly={fromEntra} disabled={fromEntra} />
          </FormControl>
          {fromEntra && <FormDescription>Sincronizado do Entra ID</FormDescription>}
          <FormMessage />
        </FormItem>
      )}
    />
  )

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{person ? 'Editar pessoa' : 'Novo terceirizado'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="space-y-3">
            {syncedField('displayName', 'Nome')}
            {syncedField('email', 'E-mail')}
            {syncedField('jobTitle', 'Cargo')}
            {syncedField('department', 'Departamento')}
            {syncedField('phone', 'Telefone')}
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
              <Button type="submit" disabled={form.formState.isSubmitting}>
                Salvar
              </Button>
            </DialogFooter>
          </form>
        </Form>
      </DialogContent>
    </Dialog>
  )
}
