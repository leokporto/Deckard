import { format, parseISO } from 'date-fns'
import { ptBR } from 'date-fns/locale'

export type PersonSource = 'entra' | 'manual'
export type AssetType =
  | 'notebook'
  | 'desktop'
  | 'physical_server'
  | 'virtual_server'
  | 'network_device'
  | 'monitor'
  | 'phone'
  | 'other'
export type AssetStatus = 'in_stock' | 'in_use' | 'in_repair' | 'retired' | 'lost'
export type ServerEnvironment = 'production' | 'test' | 'development'
export type AssignmentEndReason =
  | 'return'
  | 'transfer'
  | 'retirement'
  | 'loss'
  | 'correction'
  | 'retroactive'
  | 'offboarding'
export type LicenseKind = 'license' | 'package'
export type LicenseMetric = 'per_person' | 'per_device' | 'per_core' | 'shared'
export type LicenseOrigin = 'oem' | 'retail' | 'volume' | 'subscription' | 'partner_benefit' | 'vs_subscription'
export type LicenseBilling = 'included_in_package' | 'fixed_cost' | 'per_seat'
export type CostPeriod = 'monthly' | 'yearly' | 'one_time'
export type LicenseSource = 'manual' | 'entra'
export type GrantEndReason =
  | 'removal'
  | 'asset_retired'
  | 'asset_lost'
  | 'license_deactivated'
  | 'sync'
  | 'correction'
  | 'offboarding'
export type AccessEndReason = 'revocation' | 'offboarding' | 'correction'
export type OffboardingStatus = 'open' | 'completed' | 'cancelled'
export type OffboardingTaskKind = 'collect_asset' | 'remove_license' | 'reduce_seat' | 'revoke_access' | 'transfer_holder'
export type OffboardingTaskStatus = 'pending' | 'done' | 'not_applicable'

/** Effective date "yyyy-MM-dd" → "dd/MM/yyyy". */
export function formatDate(date: string): string {
  return format(parseISO(date), 'dd/MM/yyyy', { locale: ptBR })
}

const dateTimeFormat = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  dateStyle: 'short',
  timeStyle: 'short',
})

/** UTC moment from the API → São Paulo date and time. */
export function formatDateTime(isoUtc: string): string {
  return dateTimeFormat.format(new Date(isoUtc))
}

export const personSourceLabels: Record<PersonSource, string> = {
  entra: 'Entra ID',
  manual: 'Manual',
}

export const assetTypeLabels: Record<AssetType, string> = {
  notebook: 'Notebook',
  desktop: 'Desktop',
  physical_server: 'Servidor físico',
  virtual_server: 'Servidor virtual',
  network_device: 'Equipamento de rede',
  monitor: 'Monitor',
  phone: 'Telefone',
  other: 'Outro',
}

export const assetStatusLabels: Record<AssetStatus, string> = {
  in_stock: 'Em reserva',
  in_use: 'Em uso',
  in_repair: 'Em reparo',
  retired: 'Desativado',
  lost: 'Perdido',
}

export const serverEnvironmentLabels: Record<ServerEnvironment, string> = {
  production: 'Produção',
  test: 'Teste',
  development: 'Desenvolvimento',
}

export const endReasonLabels: Record<AssignmentEndReason, string> = {
  return: 'Devolução',
  transfer: 'Transferência',
  retirement: 'Desativação',
  loss: 'Perda',
  correction: 'Correção',
  retroactive: 'Registro retroativo',
  offboarding: 'Desligamento',
}

const isoDateInSaoPaulo = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' })

/** Today's date in São Paulo as "yyyy-MM-dd": the default effective date of a movement. */
export function todayInSaoPaulo(): string {
  return isoDateInSaoPaulo.format(new Date())
}

export const licenseKindLabels: Record<LicenseKind, string> = {
  license: 'Licença',
  package: 'Pacote',
}

export const licenseMetricLabels: Record<LicenseMetric, string> = {
  per_person: 'Por pessoa',
  per_device: 'Por dispositivo',
  per_core: 'Por core',
  shared: 'Compartilhada',
}

export const licenseOriginLabels: Record<LicenseOrigin, string> = {
  oem: 'OEM',
  retail: 'Varejo',
  volume: 'Volume',
  subscription: 'Assinatura',
  partner_benefit: 'Benefício de parceiro',
  vs_subscription: 'Visual Studio subscription',
}

export const licenseBillingLabels: Record<LicenseBilling, string> = {
  included_in_package: 'Incluída em pacote',
  fixed_cost: 'Custo fixo',
  per_seat: 'Por seat',
}

export const costPeriodLabels: Record<CostPeriod, string> = {
  monthly: 'Mensal',
  yearly: 'Anual',
  one_time: 'Pagamento único',
}

export const licenseSourceLabels: Record<LicenseSource, string> = {
  manual: 'Manual',
  entra: 'Entra ID',
}

export const grantEndReasonLabels: Record<GrantEndReason, string> = {
  removal: 'Remoção',
  asset_retired: 'Desativação do ativo',
  asset_lost: 'Perda do ativo',
  license_deactivated: 'Desativação da licença',
  sync: 'Sincronização',
  correction: 'Correção',
  offboarding: 'Desligamento',
}

export const accessEndReasonLabels: Record<AccessEndReason, string> = {
  revocation: 'Revogação',
  offboarding: 'Desligamento',
  correction: 'Correção',
}

export const offboardingStatusLabels: Record<OffboardingStatus, string> = {
  open: 'Aberto',
  completed: 'Concluído',
  cancelled: 'Cancelado',
}

export const offboardingTaskKindLabels: Record<OffboardingTaskKind, string> = {
  collect_asset: 'Recolher o ativo',
  remove_license: 'Remover a licença',
  reduce_seat: 'Reduzir o seat no portal do fornecedor',
  revoke_access: 'Revogar o acesso',
  transfer_holder: 'Transferir a titularidade',
}

export const offboardingTaskStatusLabels: Record<OffboardingTaskStatus, string> = {
  pending: 'Pendente',
  done: 'Executada',
  not_applicable: 'Não se aplica',
}

const currencyFormat = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })

/** Amount in reais → "R$ 1.234,56". */
export function formatCurrency(value: number): string {
  return currencyFormat.format(value)
}

export type AlertRule =
  | 'license_end'
  | 'license_billing'
  | 'seats_unassigned'
  | 'over_allocated'
  | 'holder_inactive'
  | 'dev_test_in_production'
  | 'disabled_account_with_items'
  | 'offboarded_with_items'
  | 'sync_failed'
export type AlertSeverity = 'info' | 'warning' | 'critical'
export type AlertCloseReason = 'resolved' | 'band_changed'

export const alertRuleLabels: Record<AlertRule, string> = {
  license_end: 'Renovação de validade',
  license_billing: 'Renovação de cobrança',
  seats_unassigned: 'Seats sem dono',
  over_allocated: 'Licença acima da quantidade',
  holder_inactive: 'Titular inativo',
  dev_test_in_production: 'Dev/teste em produção',
  disabled_account_with_items: 'Conta desabilitada com itens',
  offboarded_with_items: 'Pessoa desligada com itens',
  sync_failed: 'Falha na sincronização',
}

export const alertSeverityLabels: Record<AlertSeverity, string> = {
  info: 'Informativo',
  warning: 'Atenção',
  critical: 'Crítico',
}

export const alertCloseReasonLabels: Record<AlertCloseReason, string> = {
  resolved: 'Condição resolvida',
  band_changed: 'Mudança de faixa',
}
