# Contrato HTTP: 006-temas

Mesmas convenções da [001](../../001-pessoas-ativos/contracts/http-api.md) e seguintes: base `/api`,
JSON camelCase, momentos ISO 8601. `Reader` = Admin ou Viewer. 401, 403, 500 e 503 como na 001.
Todo endpoint declara `Results<...>` com `TypedResults`.

O usuário é sempre o do token (claim `oid`); nenhuma rota aceita id de usuário vindo do cliente.

## Preferências do próprio usuário

| Método e rota | Policy | Resultados |
|---|---|---|
| `GET /api/me/preferences` | Reader | `Ok<PreferenceResponse>` |
| `PUT /api/me/preferences` | Reader | `Ok<PreferenceResponse>`, `ValidationProblem` |
| `GET /api/me` | autenticado | sem mudança: lê só o token |

```text
PreferenceResponse        { theme: "light" | "dark" | null }
UpdatePreferenceRequest   { theme: "light" | "dark" }
```

- `GET`: `theme = null` quando o usuário nunca escolheu (segue o sistema).
- `PUT`: grava a escolha do usuário do token (upsert) e devolve o valor gravado. Repetir o mesmo
  valor é permitido e devolve `200`.
- `400` (`ValidationProblem`): `theme` ausente ou diferente de `light` e `dark`; erro no campo
  `theme` com a mensagem "Tema inválido.".
- `403`: usuário autenticado sem papel (FR-016).
- `503`: banco indisponível, como nas demais rotas (a SPA segue no tema do sistema, FR-020).
- Não há rota para apagar a preferência (FR-014).

### Exemplos

```http
GET /api/me/preferences
→ 200 { "theme": null }

PUT /api/me/preferences
{ "theme": "dark" }
→ 200 { "theme": "dark" }

PUT /api/me/preferences
{ "theme": "sepia" }
→ 400 { "title": "One or more validation errors occurred.", "errors": { "theme": ["Tema inválido."] } }
```
