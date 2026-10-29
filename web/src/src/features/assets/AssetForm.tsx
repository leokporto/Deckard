import { useEffect } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { assetTypeLabels, serverEnvironmentLabels, type AssetType, type ServerEnvironment } from '@/lib/format'
import { blankToNull, selectClassName, showApiError } from '@/lib/forms'
import { useAssets, useCreateAsset, useUpdateAsset, type AssetDetail, type AssetFieldsRequest } from './api'
import { isServer } from './rules'

const assetTypes = Object.keys(assetTypeLabels) as [AssetType, ...AssetType[]]
const environments = ['', ...Object.keys(serverEnvironmentLabels)] as ['', ...ServerEnvironment[]]

// Same rules as the API validators (AssetValidators.cs).
const schema = z
  .object({
    type: z.enum(assetTypes),
    assetTag: z.string().trim().min(1, 'A etiqueta é obrigatória.').max(50, 'Use até 50 caracteres.'),
    serialNumber: z.string().max(100, 'Use até 100 caracteres.'),
    manufacturer: z.string().max(100, 'Use até 100 caracteres.'),
    model: z.string().max(100, 'Use até 100 caracteres.'),
    purchaseDate: z.string(),
    warrantyEnd: z.string(),
    environment: z.enum(environments),
    cpuCores: z.string().regex(/^\d*$/, 'Informe um número inteiro.'),
    hostAssetId: z.string(),
    notes: z.string().max(2000, 'Use até 2000 caracteres.'),
  })
  .superRefine((values, ctx) => {
    if (values.purchaseDate && values.warrantyEnd && values.warrantyEnd < values.purchaseDate) {
      ctx.addIssue({ code: 'custom', path: ['warrantyEnd'], message: 'O fim da garantia não pode ser anterior à data de compra.' })
    }
    if (values.cpuCores !== '' && Number(values.cpuCores) <= 0) {
      ctx.addIssue({ code: 'custom', path: ['cpuCores'], message: 'A quantidade de cores deve ser maior que zero.' })
    }
  })
type FormValues = z.infer<typeof schema>

function toValues(asset?: AssetDetail): FormValues {
  return {
    type: asset?.type ?? 'notebook',
    assetTag: asset?.assetTag ?? '',
    serialNumber: asset?.serialNumber ?? '',
    manufacturer: asset?.manufacturer ?? '',
    model: asset?.model ?? '',
    purchaseDate: asset?.purchaseDate ?? '',
    warrantyEnd: asset?.warrantyEnd ?? '',
    environment: asset?.environment ?? '',
    cpuCores: asset?.cpuCores?.toString() ?? '',
    hostAssetId: asset?.host?.assetId.toString() ?? '',
    notes: asset?.notes ?? '',
  }
}

function toRequest(values: FormValues): AssetFieldsRequest {
  const server = isServer(values.type)
  return {
    assetTag: values.assetTag.trim(),
    serialNumber: blankToNull(values.serialNumber),
    manufacturer: blankToNull(values.manufacturer),
    model: blankToNull(values.model),
    purchaseDate: blankToNull(values.purchaseDate),
    warrantyEnd: blankToNull(values.warrantyEnd),
    environment: server && values.environment !== '' ? values.environment : null,
    cpuCores: server && values.cpuCores !== '' ? Number(values.cpuCores) : null,
    hostAssetId: values.type === 'virtual_server' && values.hostAssetId !== '' ? Number(values.hostAssetId) : null,
    notes: blankToNull(values.notes),
  }
}

interface AssetFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** Editing when present (the type is then fixed); creating otherwise. */
  asset?: AssetDetail
}

export function AssetFormDialog({ open, onOpenChange, asset }: AssetFormDialogProps) {
  const navigate = useNavigate()
  const assets = useAssets()
  const create = useCreateAsset()
  const update = useUpdateAsset(asset?.id ?? 0)
  const form = useForm<FormValues>({ resolver: zodResolver(schema), defaultValues: toValues(asset) })
  const type = useWatch({ control: form.control, name: 'type' })
  const hosts = (assets.data ?? []).filter((a) => a.type === 'physical_server' && a.id !== asset?.id)

  useEffect(() => {
    if (open) form.reset(toValues(asset))
  }, [open, asset, form])

  async function onSubmit(values: FormValues) {
    try {
      if (asset) {
        await update.mutateAsync(toRequest(values))
        toast.success('Ativo atualizado.')
        onOpenChange(false)
      } else {
        const created = await create.mutateAsync({ ...toRequest(values), type: values.type })
        toast.success('Ativo cadastrado.')
        onOpenChange(false)
        navigate(`/ativos/${created.id}`)
      }
    } catch (error) {
      showApiError(error, form.setError)
    }
  }

  const text = (name: 'assetTag' | 'serialNumber' | 'manufacturer' | 'model' | 'purchaseDate' | 'warrantyEnd' | 'cpuCores', label: string, inputType = 'text') => (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <Input type={inputType} {...field} />
          </FormControl>
          <FormMessage />
        </FormItem>
      )}
    />
  )

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90vh] overflow-y-auto">
        <DialogHeader>
          <DialogTitle>{asset ? 'Editar ativo' : 'Novo ativo'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="grid grid-cols-2 gap-3">
            <FormField
              control={form.control}
              name="type"
              render={({ field }) => (
                <FormItem>
                  <FormLabel>Tipo</FormLabel>
                  <FormControl>
                    <select className={selectClassName} disabled={asset !== undefined} {...field}>
                      {assetTypes.map((t) => (
                        <option key={t} value={t}>
                          {assetTypeLabels[t]}
                        </option>
                      ))}
                    </select>
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            {text('assetTag', 'Etiqueta patrimonial')}
            {text('serialNumber', 'Número de série')}
            {text('manufacturer', 'Fabricante')}
            {text('model', 'Modelo')}
            {text('purchaseDate', 'Data de compra', 'date')}
            {text('warrantyEnd', 'Fim da garantia', 'date')}
            {isServer(type) && (
              <>
                <FormField
                  control={form.control}
                  name="environment"
                  render={({ field }) => (
                    <FormItem>
                      <FormLabel>Ambiente</FormLabel>
                      <FormControl>
                        <select className={selectClassName} {...field}>
                          <option value="">—</option>
                          {Object.entries(serverEnvironmentLabels).map(([value, label]) => (
                            <option key={value} value={value}>
                              {label}
                            </option>
                          ))}
                        </select>
                      </FormControl>
                      <FormMessage />
                    </FormItem>
                  )}
                />
                {text('cpuCores', 'Cores', 'number')}
              </>
            )}
            {type === 'virtual_server' && (
              <FormField
                control={form.control}
                name="hostAssetId"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Hospedeiro</FormLabel>
                    <FormControl>
                      <select className={selectClassName} {...field}>
                        <option value="">—</option>
                        {hosts.map((h) => (
                          <option key={h.id} value={h.id}>
                            {h.assetTag}
                          </option>
                        ))}
                      </select>
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
            )}
            <FormField
              control={form.control}
              name="notes"
              render={({ field }) => (
                <FormItem className="col-span-2">
                  <FormLabel>Observações</FormLabel>
                  <FormControl>
                    <Textarea {...field} />
                  </FormControl>
                  <FormMessage />
                </FormItem>
              )}
            />
            <DialogFooter className="col-span-2">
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
