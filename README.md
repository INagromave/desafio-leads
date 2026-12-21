# Lead Management — Desafio Full Stack .NET

SPA de gerenciamento de leads com duas abas:

- **Invited**: leads novos, com as ações *Accept* e *Decline*.
- **Accepted**: leads aceitos, com os dados de contato completos.

Ao aceitar um lead com preço **acima** de US$ 500,00, aplica-se 10% de desconto. O aceite
dispara uma notificação por e-mail para `vendas@test.com`. O e-mail é falso: ele é gravado
como arquivo `.txt`.

| Invited | Accepted |
|---|---|
| ![Aba Invited](docs/screenshots/invited.png) | ![Aba Accepted](docs/screenshots/accepted.png) |

## Como executar

### Opção 1: tudo em containers (recomendado)

Pré-requisito: Docker com Compose.

```bash
docker compose up --build
```

| Endereço | O quê |
|---|---|
| http://localhost:3000 | A SPA (nginx, que também faz proxy de `/api` para a API) |
| http://localhost:5080/api/leads/invited | A API direto |
| http://localhost:3000/health | Saúde da API e do banco |

Antes da API, o serviço `migrate` roda uma vez: aplica as migrations, cria o usuário restrito
`leads_app` (com o qual a API se conecta) e semeia os leads das capturas do enunciado,
mais um de US$ 750,00 (Daniel) para mostrar o desconto.

Se alguma porta já estiver em uso (por exemplo, um SQL Server local na 1433), troque-a:
`DB_PORT=14330 API_PORT=5081 WEB_PORT=3001 docker compose up --build`.

Para ver os e-mails gerados pelos aceites:

```bash
docker compose exec api sh -c 'cat /app/emails/*.txt'
```

Para apagar o modelo de leitura (tabela `Leads`) e reconstruí-lo só a partir dos eventos:

```bash
docker compose exec api dotnet Leads.Api.dll rebuild-projections
```

Para começar do zero (apaga o banco e os e-mails): `docker compose down -v`.

### Opção 2: desenvolvimento local

Pré-requisitos: SDK do .NET 10, Node 20.19+ (ou 22.13+) e Docker para o SQL Server.

```bash
docker compose up -d --wait db               # só o SQL Server; espera ele aceitar conexões
dotnet run --project src/Leads.Api           # API em http://localhost:5080 (migra e semeia)
cd web && npm install && npm run dev         # SPA em http://localhost:5173 (proxy de /api)
```

No modo local, os e-mails ficam em `src/Leads.Api/emails/`.

### Testes

```bash
dotnet test                 # domínio, aplicação, infraestrutura e API (precisa de Docker)
cd web && npm test          # frontend
```

Os testes de integração sobem um SQL Server 2022 real com Testcontainers, com um banco novo
por teste. Nada depende de um banco pré-existente. A CI (`.github/workflows/ci.yml`) roda tudo
isso a cada push.

## Stack

| Camada | Tecnologia |
|---|---|
| API | .NET 10 (LTS), Minimal APIs, OpenAPI nativo (`/openapi/v1.json` em Development) |
| Aplicação | CQRS com MediatR 12.5 + FluentValidation |
| Domínio | DDD: aggregate `Lead` event-sourced, value objects e eventos, sem dependência de pacotes |
| Persistência | Event Sourcing com event store próprio no SQL Server (EF Core 10); projeção inline para leitura; assinatura com checkpoint para o e-mail |
| Frontend | React 19 + TypeScript estrito + Vite + TanStack Query |
| Testes | xUnit v3, Testcontainers, WebApplicationFactory, Vitest + Testing Library |

## Arquitetura

```
src/
  Leads.Domain          Lead (aggregate event-sourced): Create()/Accept()/Decline() emitem
                        eventos; Apply() reconstrói o estado; FromHistory() reidrata.
                        Money, Contact, Suburb, LeadId (value objects). Result + DomainError.
  Leads.Application     Features/Leads/: um arquivo por caso de uso (comando ou query +
                        validador + handler). Portas: ILeadRepository, IUnitOfWork,
                        ILeadQueries, IEmailSender.
  Leads.Infrastructure  EventStore/ (tabela EventStream, repositório, unidade de trabalho),
                        ReadModel/ (projeção LeadView + rebuild), Subscriptions/ (checkpoint,
                        retentativas, eventos estacionados), migrations, seed, FakeEmailSender.
  Leads.Api             Endpoints, mapeamento Result → ProblemDetails, composição.
web/                    SPA React.
tests/                  Um projeto de testes por camada.
```

As dependências apontam para dentro: Api → Infrastructure → Application → Domain.

### Fluxo do aceite

1. `POST /api/leads/{id}/accept` envia o comando `AcceptLeadCommand` pelo MediatR. O pipeline
   valida a entrada.
2. O handler carrega o `Lead` **reidratado do seu stream** (`lead-{id}` na tabela
   `EventStream`) e chama `lead.Accept(now)`. O domínio garante que só um lead *New* é
   decidido, calcula o `AcceptedPrice` e emite o evento `LeadAccepted`.
3. A unidade de trabalho acrescenta o evento ao stream com a versão seguinte e, **na mesma
   transação**, aplica a projeção na tabela de leitura `Leads`. A tela nunca vê um estado
   atrasado em relação aos eventos.
4. A assinatura `notifications`, em segundo plano, lê os eventos depois do seu checkpoint e
   os publica pelo MediatR. O handler `NotifySalesOnLeadAccepted` monta o e-mail e o
   `FakeEmailSender` grava o arquivo. O checkpoint só avança depois da entrega.

O evento é a única gravação do aceite: não há como existir aceite sem o evento que dispara o
e-mail, que era o problema que a outbox resolvia na versão anterior.

### Endpoints

| Método | Rota | Resposta |
|---|---|---|
| GET | `/api/leads/invited` | 200: leads *New*, mais recentes primeiro, **sem** telefone e e-mail |
| GET | `/api/leads/accepted` | 200: leads aceitos, com contato completo e o preço cobrado |
| POST | `/api/leads/{id}/accept` | 204; 404 se não existe; 409 se já foi decidido |
| POST | `/api/leads/{id}/decline` | 204; 404; 409 |

Toda falha volta como ProblemDetails (RFC 9457), com uma extensão `code` estável
(`Lead.NotPending`, `Lead.NotFound`, `Request.Invalid`, `Lead.ConcurrentChange`).

## Decisões

- **.NET 10 (LTS) em vez do .NET 6 pedido no enunciado.** O .NET 6 está sem suporte desde
  12/11/2024. A troca foi combinada com o avaliador. O .NET 10 tem suporte até 14/11/2028.
- **"Acima de US$ 500"** é estritamente maior: US$ 500,00 não tem desconto, US$ 500,01 tem.
  O desconto é arredondado para centavos, com meio centavo arredondado para cima
  (`MidpointRounding.AwayFromZero`). Os dois limites estão cobertos por testes.
- **O preço ofertado não é sobrescrito.** `Price` guarda o valor do convite e `AcceptedPrice`
  o valor cobrado. A aba Accepted mostra o cobrado.
- **Contato escondido até o aceite.** As capturas mostram só o primeiro nome em Invited e o
  contato completo em Accepted. A API segue essa regra: a rota de convidados não devolve
  telefone nem e-mail, em vez de apenas a tela escondê-los.
- **Uma rota por aba** em vez de `?status=`: cada aba tem um formato de resposta próprio.
- **"Notes" da aba Accepted** foi tratado como a descrição do lead, que é o que aparece no
  lugar dela na captura.
- **Decisão só a partir de *New*.** Aceitar ou recusar um lead já decidido devolve 409.
  Duas decisões simultâneas sobre o mesmo lead tentam gravar a mesma versão do stream; o
  índice único `(StreamId, Version)` barra a segunda, que recebe 409 (concorrência otimista).
- **Event store próprio no SQL Server**, em vez de um produto dedicado (EventStoreDB,
  Marten), porque o enunciado pede SQL Server + EF. A tabela `EventStream` é só de acréscimo,
  garantido pelo próprio banco: um gatilho recusa `UPDATE` e `DELETE`.
- **Projeção inline**, não assíncrona: a tabela `Leads` é atualizada na mesma transação do
  evento. Com uma projeção assíncrona, um cartão aceito poderia "voltar" para Invited no
  próximo refresh até a projeção alcançar. O custo é a escrita ficar um pouco mais lenta, o
  que não pesa neste volume. A tabela continua descartável: `rebuild-projections` apaga e
  refaz tudo a partir dos eventos.
- **Ordem sem buracos para os assinantes.** A coluna `Position` é identity, e identities podem
  ser confirmadas fora de ordem entre transações concorrentes; um assinante pularia um evento
  que confirmasse depois. Por isso quem grava no event store (o append e o rebuild) toma um
  `sp_getapplock` exclusivo na transação: com um escritor por vez, as posições ficam visíveis
  em ordem crescente. Neste volume a serialização não custa nada mensurável.
- **E-mail por assinatura em vez de enviar no handler.** A entrega é *at least once*, em
  ordem. O `MessageId` do e-mail é estável por lead (`lead-{id}-accepted`), então uma
  reentrega sobrescreve o mesmo arquivo em vez de duplicar. A assinatura usa
  `UPDLOCK, READPAST` (pode rodar em mais de uma instância). Depois de
  `Subscriptions:MaxAttempts` falhas, o evento vai para `ParkedEvents` com o erro, e os
  seguintes deixam de ficar presos atrás dele.
- **O seed grava eventos** como qualquer outro lead (os aceitos das capturas têm o seu
  `LeadAccepted`), e a assinatura começa depois deles: o histórico não dispara e-mail.
- **Uma migration inicial só.** Na passagem para Event Sourcing a migration da versão com
  tabela de estado foi substituída em vez de receber uma migration de conversão, porque nada
  tinha sido publicado. Num sistema em produção, a conversão seria gerar um `LeadCreated`
  (e o `LeadAccepted`/`LeadDeclined`) para cada linha existente.
- **Erros esperados são `Result`, não exceções.** Exceção fica só para o inesperado e para a
  perda de corrida de concorrência, que vem da camada de dados.
- **Value objects no JSON dos eventos** são lidos de volta pelas suas fábricas (`Money.Create`,
  `Contact.Create`...), então um evento gravado nunca produz um value object inválido. O tipo
  do evento é resolvido contra uma lista fechada, nunca carrega um tipo arbitrário.
- **MediatR 12.5:** a partir da versão 13 o MediatR exige licença comercial; a linha 12 segue
  Apache-2.0.
- **Datas no fuso de quem vê.** A API devolve `DateTimeOffset` e a tela formata no fuso do
  navegador, com o ano só quando não é o ano corrente ("January 4 @ 2:37 pm",
  "September 5 2018 @ 10:36 am").
- **Atualização otimista na tela.** O cartão sai da lista no clique. Se a API recusar, ele
  volta e a mensagem do servidor aparece.
- **Senha do SQL Server no `docker-compose.yml` e no `appsettings.Development.json`:** vale
  só para o container local descartável, e pode ser trocada por `MSSQL_SA_PASSWORD`.
  Produção leria a connection string de variável de ambiente ou de um cofre de segredos.
