# Data Model: Banco de produção na VM da empresa

## Schema da aplicação

Sem mudança. As tabelas `person`, `asset`, `asset_assignment`, `asset_status_change` e `sync_run` são
as de [`specs/001-pessoas-ativos/data-model.md`](../001-pessoas-ativos/data-model.md), criadas por
`0001_initial_schema.sql`, que não é editado. Nenhum script de migration novo.

## Objetos no servidor da VM

Criados pelo DBA, fora do Migrator (research R4, R6). Não são versionados como migration.

| Objeto | Escopo | Regra |
|---|---|---|
| Banco `deckard` | Servidor | Criado pelo DBA. Nível de compatibilidade 140. Modelo de recuperação compatível com o job de backup existente. `READ_COMMITTED_SNAPSHOT` desligado (padrão) |
| Login `deckard` | Servidor | Autenticação SQL, `CHECK_POLICY = ON`, `CHECK_EXPIRATION = OFF`, banco padrão `deckard`. Nenhum papel de servidor |
| Usuário `deckard` | Banco `deckard` | Mapeado ao login `deckard`; membro de `db_owner` só neste banco |
| Banco `deckard_restore_test` | Servidor | Temporário: existe só durante o teste de restauração e é apagado ao final |

## Contagens conferidas no teste de restauração

| Tabela | Mínimo antes do backup testado (FR-007) |
|---|---|
| `person` | 1 |
| `asset` | 1 |
| `asset_assignment` | 1 |

```sql
SELECT (SELECT COUNT(*) FROM dbo.person) AS person,
       (SELECT COUNT(*) FROM dbo.asset) AS asset,
       (SELECT COUNT(*) FROM dbo.asset_assignment) AS asset_assignment;
```
