# Contrato HTTP: banco indisponível

Altera apenas o corpo do 503 definido em
[`specs/001-pessoas-ativos/contracts/http-api.md`](../../001-pessoas-ativos/contracts/http-api.md).
Rotas, assinaturas `Results<...>`, status e demais erros não mudam.

## 503 Service Unavailable

Quando: falha ao abrir conexão com o banco depois das tentativas (servidor desligado, rede fora,
credencial inválida, banco inexistente), erro transitório que persiste depois das tentativas, ou
timeout de uma tentativa (research R2, R3). Vale para qualquer rota da API que acessa o banco.

```json
{
  "status": 503,
  "title": "Banco de dados indisponível",
  "detail": "O banco de dados está indisponível no momento. Tente novamente."
}
```

- `Content-Type: application/problem+json`.
- `detail` MUST NOT mencionar limite gratuito, cota ou data de retorno (spec FR-003, SC-007).
- Nenhuma escrita é gravada parcialmente: a transação inteira é desfeita.
- O motivo real (número do erro SQL) vai só para o log, em nível Error.

## Frontend

- Respostas 503 de consultas aparecem no alerta de indisponibilidade do layout, com `title` e
  `detail` da resposta.
- Nenhum aviso aparece enquanto uma requisição está pendente, além do indicador de carregamento (spec
  FR-001, FR-002).

## `/api/health`

Sem mudança: anônimo, não consulta o banco, responde `200 {"status":"ok"}` mesmo com o banco fora do
ar.
