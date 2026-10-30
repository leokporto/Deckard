import { useEffect } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { z } from 'zod'
import { useNavigate } from 'react-router-dom'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from '@/components/ui/form'
import { Input } from '@/components/ui/input'
import { Textarea } from '@/components/ui/textarea'
import { usePeople } from '@/features/people/api'
import {
  costPeriodLabels,
  licenseBillingLabels,
  licenseKindLabels,
  licenseMetricLabels,
  licenseOriginLabels,
  type CostPeriod,
  type LicenseBilling,
  type LicenseKind,
  type LicenseMetric,
  type LicenseOrigin,
} from '@/lib/format'
import { blankToNull, selectClassName, showApiError } from '@/lib/forms'
import { useCreateLicense, useLicenses, useUpdateLicense, type LicenseDetail, type LicenseFieldsRequest } from './api'
import { isHttpUrl } from './rules'

const kinds = Object.keys(licenseKindLabels) as [LicenseKind, ...LicenseKind[]]
const metrics = ['', ...Object.keys(licenseMetricLabels)] as ['', ...LicenseMetric[]]
const origins = ['', ...Object.keys(licenseOriginLabels)] as ['', ...LicenseOrigin[]]
const billings = ['', ...Object.keys(licenseBillingLabels)] as ['', ...LicenseBilling[]]
const costPeriods = ['', ...Object.keys(costPeriodLabels)] as ['', ...CostPeriod[]]

// Same rules as the API validators (LicenseValidators.cs).
const licenseSchema = z
  .object({
    kind: z.enum(kinds),
    parentId: z.string(),
    name: z.string().trim().min(1, 'O nome é obrigatório.').max(200, 'Use até 200 caracteres.'),
    vendor: z.string().max(200, 'Use até 200 caracteres.'),
    metric: z.enum(metrics),
    quantity: z.string().regex(/^\d*$/, 'Informe um número inteiro maior ou igual a zero.'),
    origin: z.enum(origins),
    billing: z.enum(billings),
    startDate: z.string(),
    endDate: z.string(),
    nextBillingDate: z.string(),
    cost: z.string().regex(/^(\d+([.,]\d{1,2})?)?$/, 'Informe um valor com até 2 casas decimais.'),
    costPeriod: z.enum(costPeriods),
    contract: z.string().max(200, 'Use até 200 caracteres.'),
    portalUrl: z.string().max(500, 'Use até 500 caracteres.'),
    holderPersonId: z.string(),
    devTestOnly: z.boolean(),
    notes: z.string().max(2000, 'Use até 2000 caracteres.'),
    /** Entra licenses may keep the next billing date empty (FR-006). */
    requireNextBilling: z.boolean(),
  })
  .superRefine((v, ctx) => {
    // A package has no metric, quantity or package of its own (FR-008).
    if (v.kind === 'license' && v.metric === '') {
      ctx.addIssue({ code: 'custom', path: ['metric'], message: 'A métrica é obrigatória.' })
    }
    if (v.kind === 'license' && v.metric !== '' && v.metric !== 'shared' && v.quantity === '') {
      ctx.addIssue({ code: 'custom', path: ['quantity'], message: 'A quantidade é obrigatória, exceto em licença compartilhada.' })
    }
    if (v.origin === 'oem' && v.metric !== 'per_device' && v.metric !== 'per_core') {
      ctx.addIssue({ code: 'custom', path: ['metric'], message: 'Licença OEM deve ser por dispositivo ou por core.' })
    }
    if (v.billing === 'included_in_package' && v.parentId === '') {
      ctx.addIssue({ code: 'custom', path: ['billing'], message: 'Licença incluída em pacote precisa do pacote informado.' })
    }
    if (v.billing === 'per_seat' && v.requireNextBilling && v.nextBillingDate === '') {
      ctx.addIssue({ code: 'custom', path: ['nextBillingDate'], message: 'Licença por seat precisa da próxima data de cobrança.' })
    }
    if (v.startDate && v.endDate && v.endDate < v.startDate) {
      ctx.addIssue({ code: 'custom', path: ['endDate'], message: 'O fim da vigência não pode ser anterior ao início.' })
    }
    if (v.cost !== '' && v.costPeriod === '') {
      ctx.addIssue({ code: 'custom', path: ['costPeriod'], message: 'Informe a periodicidade do custo.' })
    }
    if (v.portalUrl.trim() !== '' && !isHttpUrl(v.portalUrl.trim())) {
      ctx.addIssue({ code: 'custom', path: ['portalUrl'], message: 'Informe um endereço completo começando com http:// ou https://.' })
    }
  })
export type LicenseFormValues = z.infer<typeof licenseSchema>

function toValues(license?: LicenseDetail): LicenseFormValues {
  return {
    kind: license?.kind ?? 'license',
    parentId: license?.parentId?.toString() ?? '',
    name: license?.name ?? '',
    vendor: license?.vendor ?? '',
    metric: license?.metric ?? '',
    quantity: license?.quantity?.toString() ?? '',
    origin: license?.origin ?? '',
    billing: license?.billing ?? '',
    startDate: license?.startDate ?? '',
    endDate: license?.endDate ?? '',
    nextBillingDate: license?.nextBillingDate ?? '',
    cost: license?.cost?.toString() ?? '',
    costPeriod: license?.costPeriod ?? '',
    contract: license?.contract ?? '',
    portalUrl: license?.portalUrl ?? '',
    holderPersonId: license?.holder?.personId.toString() ?? '',
    devTestOnly: license?.devTestOnly ?? false,
    notes: license?.notes ?? '',
    requireNextBilling: license?.source !== 'entra',
  }
}

function toRequest(v: LicenseFormValues): LicenseFieldsRequest {
  const license = v.kind === 'license'
  return {
    parentId: license && v.parentId !== '' ? Number(v.parentId) : null,
    name: v.name.trim(),
    vendor: blankToNull(v.vendor),
    metric: license && v.metric !== '' ? v.metric : null,
    quantity: license && v.quantity !== '' ? Number(v.quantity) : null,
    origin: v.origin === '' ? null : v.origin,
    billing: v.billing === '' ? null : v.billing,
    startDate: blankToNull(v.startDate),
    endDate: blankToNull(v.endDate),
    nextBillingDate: blankToNull(v.nextBillingDate),
    cost: v.cost === '' ? null : Number(v.cost.replace(',', '.')),
    costPeriod: v.costPeriod === '' ? null : v.costPeriod,
    contract: blankToNull(v.contract),
    portalUrl: blankToNull(v.portalUrl),
    holderPersonId: v.holderPersonId === '' ? null : Number(v.holderPersonId),
    devTestOnly: v.devTestOnly,
    notes: blankToNull(v.notes),
  }
}

interface LicenseFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** Editing when present; creating otherwise. */
  license?: LicenseDetail
}

type TextField = 'name' | 'vendor' | 'quantity' | 'startDate' | 'endDate' | 'nextBillingDate' | 'cost' | 'contract' | 'portalUrl'
type SelectField = 'parentId' | 'metric' | 'origin' | 'billing' | 'costPeriod' | 'holderPersonId'

export function LicenseFormDialog({ open, onOpenChange, license }: LicenseFormDialogProps) {
  const navigate = useNavigate()
  const people = usePeople()
  const licenses = useLicenses()
  const create = useCreateLicense()
  const update = useUpdateLicense(license?.id ?? 0)
  const form = useForm<LicenseFormValues>({ resolver: zodResolver(licenseSchema), defaultValues: toValues(license) })
  const metric = useWatch({ control: form.control, name: 'metric' })
  const kind = useWatch({ control: form.control, name: 'kind' })
  const isPackage = kind === 'package'
  // One level only: a license may belong to an active package, never to itself.
  const packages = (licenses.data ?? []).filter((l) => l.kind === 'package' && l.isActive && l.id !== license?.id)
  // FR-030: what Entra ID owns is read only here and on the API.
  const entra = license?.source === 'entra'
  const mirrored = new Set<string>(entra ? ['name', 'vendor', 'metric', 'quantity', 'origin'] : [])

  useEffect(() => {
    if (open) form.reset(toValues(license))
  }, [open, license, form])

  async function onSubmit(values: LicenseFormValues) {
    try {
      if (license) {
        await update.mutateAsync(toRequest(values))
        toast.success('Licença atualizada.')
        onOpenChange(false)
      } else {
        const created = await create.mutateAsync({ ...toRequest(values), kind: values.kind })
        toast.success(values.kind === 'package' ? 'Pacote cadastrado.' : 'Licença cadastrada.')
        onOpenChange(false)
        navigate(`/licencas/${created.id}`)
      }
    } catch (error) {
      showApiError(error, form.setError)
    }
  }

  const text = (name: TextField, label: string, inputType = 'text') => (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <Input type={inputType} readOnly={mirrored.has(name)} {...field} />
          </FormControl>
          <FormMessage />
        </FormItem>
      )}
    />
  )

  const select = (name: SelectField, label: string, options: [string, string][]) => (
    <FormField
      control={form.control}
      name={name}
      render={({ field }) => (
        <FormItem>
          <FormLabel>{label}</FormLabel>
          <FormControl>
            <select className={selectClassName} {...field} disabled={mirrored.has(name)}>
              <option value="">—</option>
              {options.map(([value, optionLabel]) => (
                <option key={value} value={value}>
                  {optionLabel}
                </option>
              ))}
            </select>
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
          <DialogTitle>{license ? `Editar ${licenseKindLabels[license.kind].toLowerCase()}` : 'Novo cadastro'}</DialogTitle>
        </DialogHeader>
        <Form {...form}>
          <form onSubmit={form.handleSubmit(onSubmit)} className="grid grid-cols-2 gap-3">
            {entra && (
              <p className="text-muted-foreground col-span-2 text-sm">
                Sincronizado do Entra ID: nome, fornecedor, métrica, quantidade e origem não são editáveis aqui.
              </p>
            )}
            {!license && (
              <FormField
                control={form.control}
                name="kind"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Tipo</FormLabel>
                    <FormControl>
                      <select className={selectClassName} {...field}>
                        {kinds.map((k) => (
                          <option key={k} value={k}>
                            {licenseKindLabels[k]}
                          </option>
                        ))}
                      </select>
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
            )}
            {text('name', 'Nome')}
            {text('vendor', 'Fornecedor')}
            {!isPackage && select('parentId', 'Pacote', packages.map((p) => [p.id.toString(), p.name]))}
            {!isPackage && select('metric', 'Métrica', Object.entries(licenseMetricLabels))}
            {!isPackage && text('quantity', metric === 'shared' ? 'Quantidade (opcional)' : 'Quantidade', 'number')}
            {select('origin', 'Origem', Object.entries(licenseOriginLabels))}
            {select('billing', 'Cobrança', Object.entries(licenseBillingLabels))}
            {text('startDate', 'Início da vigência', 'date')}
            {text('endDate', 'Fim da vigência', 'date')}
            {text('nextBillingDate', 'Próxima cobrança', 'date')}
            {text('cost', 'Custo (R$)')}
            {select('costPeriod', 'Periodicidade do custo', Object.entries(costPeriodLabels))}
            {text('contract', 'Contrato')}
            {text('portalUrl', 'Portal do fornecedor')}
            {select(
              'holderPersonId',
              'Titular',
              (people.data ?? []).map((p) => [p.id.toString(), p.displayName]),
            )}
            <FormField
              control={form.control}
              name="devTestOnly"
              render={({ field }) => (
                <FormItem className="col-span-2 flex items-center gap-2">
                  <FormControl>
                    <Checkbox checked={field.value} onCheckedChange={(checked) => field.onChange(checked === true)} />
                  </FormControl>
                  <FormLabel>Restrita a desenvolvimento e teste</FormLabel>
                </FormItem>
              )}
            />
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
