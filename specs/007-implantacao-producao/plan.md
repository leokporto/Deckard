# Implementation Plan: Implantação em produção

**Branch**: `spec007-implantacao-producao` (a criar) | **Date**: 2026-12-17 | **Spec**: [spec.md](spec.md)

## Summary

A imagem é gerada na máquina de desenvolvimento, enviada ao Docker Hub e baixada pelo servidor, que só
precisa de Docker, do `compose.prod.yaml` e do `.env`. O compose sobe três contêineres: `migrator`
(cria a estrutura no banco e termina), `app` (API e telas) e `cloudflared` (endereço público). Depois
vêm uma conferência curta com registros `TESTE` e a carga dos dados reais.

Nenhuma regra, tela ou permissão muda; em `api/`, só a versão de dois pacotes. O passo a passo fica em [`deploy/README.md`](../../deploy/README.md).

## Technical Context

**Language/Version**: sem mudança (.NET 10, React). O .NET vai dentro da imagem, não no servidor

**Primary Dependencies**: Docker Hub (repositório privado); `cloudflare/cloudflared` em `2026.10.6`

**Storage**: SQL Server 2017 da VM da empresa; scripts `0001` a `0005`, nenhum novo

**Testing**: imagem testada localmente com SQL Server 2017; conferência em produção pelo roteiro

**Target Platform**: servidor Ubuntu dedicado, com Docker

**Constraints**: nenhuma porta aberta para a internet; nenhum segredo no repositório

## Decisões

| Decisão | Motivo |
|---|---|
| Gerar aqui, enviar ao Docker Hub e baixar no servidor | O servidor fica sem código-fonte nem ferramentas de build |
| Repositório **privado** no Docker Hub | A imagem contém o sistema inteiro; um `push` sem criar o repositório antes pode deixá-lo público |
| `DECKARD_IMAGE` no `.env` (`<conta>/deckard:1.0.0`) | Identifica a versão; voltar é trocar por uma anterior e subir de novo |
| `VITE_*` como `--build-arg`, e o build falha se faltar | Sem elas a tela de login não funciona; são identificadores públicos, não segredos |
| Verificação de saúde com `bash` | A imagem não tem `wget`, que o compose usava; o contêiner ficaria sempre `unhealthy` |
| `Microsoft.Identity.Web` 4.16.1 e `Microsoft.Bcl.Cryptography` 10.0.16 | As versões anteriores têm vulnerabilidades publicadas (GHSA-699m-v2jh-245p e GHSA-jhxf-6qff-p2jg) e o build as recusa. O segundo já vinha por outros pacotes; só foi fixado |
| Volta sem restaurar o banco, salvo falha do `migrator` | A versão antiga roda sobre a estrutura nova (testado); restaurar só é preciso quando a mudança do banco falha |

Testado em 2026-12-17 com contêineres descartáveis e o `compose.prod.yaml` real: sobe saudável, aplica
os 5 scripts, recusa pedido sem login (401), e pessoa, ativo e vínculo continuam nas duas formas de volta
(com restauração, 14 s). Com o `migrator` em falha, o `app` não sobe. Suíte completa: 509 testes verdes.

## Constitution Check

Verificado contra a 3.0.1: sem violação. Pontos que a feature toca:

| Princípio | Como atende |
|---|---|
| III. Histórico imutável | Registros `TESTE` são encerrados, nunca apagados; restaurar o banco só em publicação que falhou |
| IV. Entra somente leitura | Endereço de retorno e contas de teste são ajustados pela TI no Entra ID |
| VII. Schema SQL é a fonte | Nenhum script novo nem alterado |
| X. Segurança | Compose não sobe com variável faltando; nenhuma porta publicada |
| XI. Containers | API, telas e migrator na mesma imagem; banco na VM |

## Arquivos

```text
Dockerfile           # recebe VITE_*, versão e commit
.dockerignore        # ignora também .env.local
compose.prod.yaml    # imagem do Docker Hub, verificação de saúde, versão fixa do cloudflared
api/src/**/*.csproj  # dois pacotes atualizados por segurança
deploy/README.md     # gerar, enviar, subir, conferir e voltar
```
