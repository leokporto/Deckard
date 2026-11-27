# Quickstart: validar a 006-temas em dev

## Pré-requisitos

```bash
docker compose up -d db                              # SQL Server :14330
dotnet run   --project api/src/Deckard.Migrator      # aplica 0005_user_preference.sql no banco de dev
dotnet watch --project api/src/Deckard.Api           # :5080 (user-secrets de dev)
cd web/src && npm run dev                            # :5173
```

Contas de teste do tenant: uma Admin, uma Viewer e uma sem papel. Dois navegadores (ou um normal e
uma janela anônima).

## Testes automatizados

```bash
dotnet test api/Deckard.slnx
cd web/src && npm run lint && npx tsc --noEmit -p tsconfig.app.json && npx vitest run
```

Cobrem ([research.md](research.md) R11): GET sem linha → `null`; PUT e GET; PUT repetido sem
duplicar; isolamento entre usuários; mesmo `oid` com outro nome; 400; 403 sem papel; troca na SPA
com PUT; volta e toast na falha; sistema sem escolha; logo e `aria-pressed`.

## Roteiro manual

1. **Sistema, sem escolha**: com o Windows em modo claro, entrar como Viewer pela primeira vez.
   Esperado: Off-white, sol destacado, logo grafite. Em Configurações → Personalização → Cores,
   mudar para escuro com o Deckard aberto. Esperado: passa para Nord sem recarregar.
2. **Botões**: passar o mouse no sol e na lua (dicas "Tema claro" / "Tema escuro"); navegar até eles
   com Tab e acionar com Enter e Espaço; com o Narrador, conferir o nome e o estado "pressionado".
3. **Troca**: com um formulário preenchido e um diálogo aberto, clicar no outro tema. Esperado: tudo
   muda em menos de 1 s, nada se perde.
4. **Escolha vale sobre o sistema**: com Nord escolhido, mudar o Windows para claro. Esperado: o
   Deckard continua em Nord.
5. **Recarregar e outro navegador**: recarregar (F5) e entrar com o mesmo usuário no outro
   navegador. Esperado: Nord nos dois; nenhuma tela com conteúdo aparece em Off-white antes (só o
   "Entrando…" pode estar no tema do sistema).
6. **Dois usuários**: no outro navegador, entrar como Admin e escolher Off-white. Voltar ao primeiro
   e recarregar. Esperado: o Viewer continua em Nord e o Admin em Off-white. Conferir no banco:
   `SELECT * FROM user_preference` tem uma linha por usuário.
7. **Sem papel**: entrar com a conta sem papel. Esperado: tela "sem acesso" no tema do sistema, sem
   botões de tema; nenhuma linha nova em `user_preference`.
8. **Gravação falha**: com o Deckard aberto, parar o banco (`docker compose stop db`) e clicar no
   outro tema. Esperado: volta ao tema anterior e aparece o toast "Não foi possível salvar o tema.".
   Subir o banco de novo.
9. **Leitura falha**: parar o banco e recarregar. Esperado: o Deckard abre no tema do sistema, com o
   aviso de indisponibilidade da 002, e segue o sistema. Parar a API inteira e recarregar: a tela de
   erro aparece no tema do sistema. Subir tudo de novo.
10. **Percorrer nos dois temas**: ativos (lista, detalhe, movimentação), pessoas (lista, detalhe,
    sincronizar), licenças (lista, detalhe, seats sem dono, sobrealocada, concessões), sistemas,
    desligamento (checklist, aviso de seat manual, concluir), avisos (abertos, histórico,
    execuções, selos de gravidade, contador de não lidos), diálogos de confirmação, calendário,
    selects, dicas e toasts de sucesso e erro. Esperado: todo texto legível; nenhum fundo branco
    puro no Off-white; logo legível no cabeçalho dos dois temas.
11. **Contraste por amostragem**: com as ferramentas do navegador (inspecionar → contraste), conferir
    texto comum, texto secundário, selo crítico, selo de atenção e contador de não lidos nos dois
    temas. Esperado: 4,5:1 ou mais, como na tabela de [research.md](research.md) R4.

## Registro da validação

Ao final, anotar aqui a data, quem validou e qualquer diferença encontrada. Diferença vira pergunta
ao responsável, não correção silenciosa.
