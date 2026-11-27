import { formatDate, formatDateTime } from '@/lib/format'
import type { AlertItem, PersonItem } from './api'

export interface AlertLink {
  label: string
  /** SPA route, or an absolute URL when `external`. */
  to: string
  external?: boolean
}

export interface AlertMessage {
  title: string
  description: string
  links: AlertLink[]
}

function plural(count: number, one: string, many: string): string {
  return `${count} ${count === 1 ? one : many}`
}

/** "vence em 25 dias (30/06/2027)", "vence hoje (…)" or "venceu há 3 dias (…)". */
function due(daysLeft: number, date: string | null): string {
  const when = date ? ` (${formatDate(date)})` : ''
  if (daysLeft > 0) return `vence em ${plural(daysLeft, 'dia', 'dias')}${when}`
  if (daysLeft === 0) return `vence hoje${when}`
  return `venceu há ${plural(-daysLeft, 'dia', 'dias')}${when}`
}

const licenseLink = (id: number | null, label: string): AlertLink[] => (id === null ? [] : [{ label, to: `/licencas/${id}` }])
const personLink = (id: number | null, label: string): AlertLink[] => (id === null ? [] : [{ label, to: `/pessoas/${id}` }])

function itemLink(item: PersonItem): AlertLink {
  switch (item.kind) {
    case 'asset':
      return { label: item.name, to: `/ativos/${item.id}` }
    case 'license':
      return { label: item.name, to: `/licencas/${item.id}` }
    case 'access':
      return { label: item.name, to: `/sistemas/${item.id}` }
  }
}

function itemList(items: PersonItem[]): string {
  return items.map((i) => i.name).join(', ')
}

/** Title, description and links of an alert, in pt-BR (research R7: the API stores only data). */
export function alertMessage(alert: AlertItem): AlertMessage {
  switch (alert.rule) {
    case 'license_end': {
      const p = alert.payload
      if (p.kind === 'package') {
        const affected = p.children.map((c) => `${c.name} (${plural(c.openGrants, 'concessão', 'concessões')})`).join(', ')
        return {
          title: `Pacote ${p.licenseName}: validade ${due(p.daysLeft, alert.targetDate)}`,
          description: affected ? `Deixam de valer junto: ${affected}.` : 'Nenhuma licença filha herda esta validade.',
          links: [
            ...licenseLink(alert.licenseId, p.licenseName),
            ...p.children.map((c) => ({ label: c.name, to: `/licencas/${c.licenseId}` })),
          ],
        }
      }
      return {
        title: `${p.licenseName}: validade ${due(p.daysLeft, alert.targetDate)}`,
        description: 'Renove a licença ou atualize a data de validade.',
        links: licenseLink(alert.licenseId, p.licenseName),
      }
    }
    case 'license_billing': {
      const p = alert.payload
      return {
        title: `${p.kind === 'package' ? 'Pacote ' : ''}${p.licenseName}: próxima cobrança ${due(p.daysLeft, alert.targetDate)}`,
        description: 'Confira a renovação e atualize a próxima data de cobrança depois do pagamento.',
        links: licenseLink(alert.licenseId, p.licenseName),
      }
    }
    case 'seats_unassigned': {
      const p = alert.payload
      return {
        title: `${p.licenseName}: ${plural(p.unassignedSeats, 'seat pago sem dono', 'seats pagos sem dono')}`,
        description: `Próxima cobrança em ${formatDate(p.nextBillingDate)}. Reduza a quantidade no portal do fornecedor antes dela.`,
        links: [
          ...licenseLink(alert.licenseId, p.licenseName),
          ...(p.portalUrl ? [{ label: 'Portal do fornecedor', to: p.portalUrl, external: true }] : []),
        ],
      }
    }
    case 'over_allocated': {
      const p = alert.payload
      return {
        title: `${p.licenseName}: concedida acima da quantidade`,
        description: `Quantidade ${p.quantity}, consumo ${p.consumed}: excesso de ${p.excess}.`,
        links: licenseLink(alert.licenseId, p.licenseName),
      }
    }
    case 'holder_inactive': {
      const p = alert.payload
      const status = [p.holderDisabled && 'desabilitado no Entra ID', p.holderOffboarded && 'desligado no Deckard']
        .filter(Boolean)
        .join(' e ')
      const targets = p.targets.map((t) => t.name).join(', ')
      return {
        title: `${p.licenseName}: titular ${status}`,
        description: `${p.holderName} é titular.${targets ? ` Dependem desta licença: ${targets}.` : ''} Transfira a titularidade.`,
        links: [
          ...licenseLink(alert.licenseId, p.licenseName),
          ...personLink(alert.personId, p.holderName),
          ...p.targets.map((t) => ({ label: t.name, to: t.kind === 'person' ? `/pessoas/${t.id}` : `/ativos/${t.id}` })),
        ],
      }
    }
    case 'dev_test_in_production': {
      const p = alert.payload
      return {
        title: `${p.licenseName}: licença de desenvolvimento e teste em servidor de produção`,
        description: `Concedida ao servidor ${p.assetTag}.`,
        links: [...licenseLink(alert.licenseId, p.licenseName), { label: p.assetTag, to: `/ativos/${p.assetId}` }],
      }
    }
    case 'disabled_account_with_items': {
      const p = alert.payload
      return {
        title: `${p.personName}: conta desabilitada no Entra ID com itens concedidos`,
        description: `Ainda com ${itemList(p.items)}. Inicie o desligamento para recolher o que falta.`,
        links: [...personLink(alert.personId, p.personName), ...p.items.map(itemLink)],
      }
    }
    case 'offboarded_with_items': {
      const p = alert.payload
      const items = p.items.map((i) => (i.fromEntra ? `${i.name} (ainda atribuída no Entra ID)` : i.name)).join(', ')
      return {
        title: `${p.personName}: desligada em ${formatDate(p.offboardedOn)} com itens concedidos`,
        description: `Ainda com ${items}.`,
        links: [...personLink(alert.personId, p.personName), ...p.items.map(itemLink)],
      }
    }
    case 'sync_failed': {
      const p = alert.payload
      return {
        title: 'Falha na sincronização com o Entra ID',
        description: `Em ${formatDateTime(p.startedAt)}: ${p.errorMessage ?? 'sem mensagem de erro'}. Os avisos usam os dados da última sincronização bem-sucedida.`,
        links: [],
      }
    }
  }
}
