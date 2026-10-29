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
export type AssignmentEndReason = 'return' | 'transfer' | 'retirement' | 'loss' | 'correction' | 'retroactive'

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
}

const isoDateInSaoPaulo = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo' })

/** Today's date in São Paulo as "yyyy-MM-dd": the default effective date of a movement. */
export function todayInSaoPaulo(): string {
  return isoDateInSaoPaulo.format(new Date())
}
