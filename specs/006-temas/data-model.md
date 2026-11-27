# Data Model: 006-temas

## Tabela `dbo.user_preference` (migration `0005_user_preference.sql`)

Preferência de interface de um usuário do Deckard. Configuração, não vínculo: uma linha por usuário,
atualizada no lugar e nunca apagada (plan, nota 1; [research.md](research.md) R1).

| Coluna | Tipo | Regra |
|---|---|---|
| `user_oid` | `uniqueidentifier` | PK (`pk_user_preference`). Claim `oid` do token; nunca vem do cliente |
| `theme` | `varchar(10)` NOT NULL | `ck_user_preference_theme`: `theme IN ('light', 'dark')` |
| `updated_at` | `datetime2(3)` NOT NULL | Momento da última gravação, em UTC |
| `updated_by` | `nvarchar(256)` NOT NULL | `CurrentUser.Username` no momento da gravação; só diagnóstico |

- **Sem linha** = o usuário nunca escolheu e segue o tema do sistema.
- **Gravação**: upsert numa transação: `UPDATE … WITH (UPDLOCK, HOLDLOCK) WHERE user_oid = @Oid`;
  se nenhuma linha mudou, `INSERT` (R1).
- **Nunca** `DELETE`. Não há FK para `person`: a identidade é a conta do Entra, não o cadastro.
- Script só aditivo; `0001`–`0004` não mudam.

### Valores de `theme`

| Valor | Tema | Logo |
|---|---|---|
| `light` | Off-white | `deckardw.png` (grafite) |
| `dark` | Nord | `deckardb.png` (ciano) |

### Estados

```text
(sem linha) ──PUT light|dark──▶ light | dark ──PUT light|dark──▶ light | dark
  segue o sistema                 escolha vale                   atualizada no lugar
```

Não há volta para "sem linha" (FR-014).

## Tema na SPA (não persistido)

| Estado | Origem | Tema efetivo |
|---|---|---|
| Escolha `light`/`dark` | `GET /api/me/preferences` ou a última troca | a escolha |
| Sem escolha (`null`, erro de leitura, sem papel, antes do login) | — | `prefers-color-scheme`: `dark` → Nord; qualquer outro → Off-white, acompanhando mudanças |

O tema efetivo é aplicado como a classe `dark` em `<html>` (presente = Nord). Os valores dos tokens
de cor de cada tema estão em [research.md](research.md) R4.
