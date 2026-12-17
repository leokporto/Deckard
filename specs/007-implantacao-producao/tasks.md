# Tasks: Implantação em produção

**Input**: [spec.md](spec.md), [plan.md](plan.md)

## Aqui

- [X] T001 `Dockerfile` e `.dockerignore`: receber `VITE_*`, versão e commit; ignorar `.env.local`
- [X] T002 `compose.prod.yaml`: imagem por `DECKARD_IMAGE`, verificação de saúde sem `wget`, `cloudflared` fixo
- [X] T003 `deploy/README.md`: gerar, enviar, subir, conferir e voltar
- [X] T003a Atualizar os dois pacotes com vulnerabilidade publicada e rodar a suíte completa
- [X] T003b Testar o `compose.prod.yaml` com SQL Server 2017: sobe saudável, cria a estrutura, e os
  registros continuam depois de uma volta
- [X] T004 Gerar a imagem `1.0.0` com a configuração real de login
- [X] T005 Criar o repositório privado no Docker Hub e enviar a imagem (digest `sha256:c84f9e3a…`)
- [ ] T005a Commit dos arquivos da 007 e tag `v1.0.0` (a imagem saiu destes arquivos ainda sem commit)

## No servidor

- [ ] T006 Copiar `compose.prod.yaml`, preencher o `.env`, cadastrar o endereço público na Cloudflare e no
  Entra ID
- [ ] T007 `docker compose pull` e `up -d`; os três contêineres no ar
- [ ] T008 Conferência de `deploy/README.md` (seção 7), com os registros `TESTE` encerrados ao final
- [ ] T009 Na manhã seguinte, ver se a rotina das 03:00 rodou

## Carga dos dados reais

- [ ] T010 Ativos e com quem estão, conferidos um a um
- [ ] T011 Pacotes, licenças e concessões; campos dos planos Microsoft 365
- [ ] T012 Sistemas e acessos
