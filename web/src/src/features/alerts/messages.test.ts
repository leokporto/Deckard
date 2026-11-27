import { describe, expect, it } from 'vitest'
import type { AlertItem } from './api'
import { alertMessage } from './messages'
import { devTest, overAllocated, packageEnd } from './testData'

const base = {
  id: 1,
  severity: 'warning',
  band: null,
  targetDate: null,
  licenseId: 5,
  personId: null,
  assetId: null,
  openedAt: '2026-03-15T06:00:00Z',
  lastSeenAt: '2026-03-15T06:00:00Z',
  closedAt: null,
  closeReason: null,
  read: false,
} as const

describe('alertMessage', () => {
  it('lists the children and grants of a package that is about to expire', () => {
    const message = alertMessage(packageEnd())

    expect(message.title).toBe('Pacote Benefícios Parceiro: validade vence em 25 dias (30/06/2027)')
    expect(message.description).toBe('Deixam de valer junto: Microsoft 365 E3 (2 concessões), Visio (1 concessão).')
    expect(message.links.map((l) => l.to)).toEqual(['/licencas/9', '/licencas/10', '/licencas/11'])
  })

  it('says how long ago an overdue license expired', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'license_end',
      band: 7,
      targetDate: '2026-03-12',
      payload: { licenseName: 'Antivírus', kind: 'license', daysLeft: -3, children: [] },
    }

    expect(alertMessage(alert).title).toBe('Antivírus: validade venceu há 3 dias (12/03/2026)')
  })

  it('describes a billing renewal', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'license_billing',
      band: 30,
      targetDate: '2026-04-04',
      payload: { licenseName: 'Claude Team', kind: 'license', daysLeft: 1 },
    }

    expect(alertMessage(alert).title).toBe('Claude Team: próxima cobrança vence em 1 dia (04/04/2026)')
  })

  it('points unassigned seats to the vendor portal', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'seats_unassigned',
      payload: { licenseName: 'Claude Team', unassignedSeats: 2, nextBillingDate: '2026-12-20', portalUrl: 'https://portal.example' },
    }

    const message = alertMessage(alert)
    expect(message.title).toBe('Claude Team: 2 seats pagos sem dono')
    expect(message.description).toContain('20/12/2026')
    expect(message.links).toContainEqual({ label: 'Portal do fornecedor', to: 'https://portal.example', external: true })
  })

  it('shows the excess of an over-allocated license', () => {
    expect(alertMessage(overAllocated()).description).toBe('Quantidade 2, consumo 3: excesso de 1.')
  })

  it('names the holder status and the targets that depend on the license', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'holder_inactive',
      personId: 4,
      payload: {
        licenseName: 'Visual Studio',
        holderName: 'Ana',
        holderDisabled: true,
        holderOffboarded: true,
        targets: [{ kind: 'asset', id: 30, name: 'SRV-TESTE' }],
      },
    }

    const message = alertMessage(alert)
    expect(message.title).toBe('Visual Studio: titular desabilitado no Entra ID e desligado no Deckard')
    expect(message.links.map((l) => l.to)).toEqual(['/licencas/5', '/pessoas/4', '/ativos/30'])
  })

  it('links the production server of a dev/test license', () => {
    const message = alertMessage(devTest())

    expect(message.description).toBe('Concedida ao servidor SRV-01.')
    expect(message.links.map((l) => l.to)).toEqual(['/licencas/8', '/ativos/30'])
  })

  it('asks to start the offboarding of a disabled account with items', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'disabled_account_with_items',
      severity: 'critical',
      licenseId: null,
      personId: 4,
      payload: { personName: 'Davi', items: [{ kind: 'asset', id: 12, name: 'NB-012' }, { kind: 'access', id: 3, name: 'ERP' }] },
    }

    const message = alertMessage(alert)
    expect(message.description).toBe('Ainda com NB-012, ERP. Inicie o desligamento para recolher o que falta.')
    expect(message.links.map((l) => l.to)).toEqual(['/pessoas/4', '/ativos/12', '/sistemas/3'])
  })

  it('marks what an offboarded person still has in Entra ID', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'offboarded_with_items',
      severity: 'critical',
      licenseId: null,
      personId: 4,
      payload: {
        personName: 'Davi',
        offboardedOn: '2026-02-28',
        items: [{ kind: 'license', id: 10, name: 'Microsoft 365 E3', fromEntra: true }],
      },
    }

    const message = alertMessage(alert)
    expect(message.title).toBe('Davi: desligada em 28/02/2026 com itens concedidos')
    expect(message.description).toBe('Ainda com Microsoft 365 E3 (ainda atribuída no Entra ID).')
  })

  it('shows the error of the failed sync', () => {
    const alert: AlertItem = {
      ...base,
      rule: 'sync_failed',
      licenseId: null,
      payload: { syncRunId: 3, startedAt: '2026-03-15T06:00:00Z', errorMessage: 'Graph indisponível' },
    }

    expect(alertMessage(alert).description).toContain('Graph indisponível')
  })
})
