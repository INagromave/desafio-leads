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

Na primeira subida, a API aplica as migrations e semeia os leads das capturas do enunciado,
mais um de US$ 750,00 (Daniel) para mostrar o desconto.

Para ver os e-mails gerados pelos aceites:

```bash
docker compose exec api sh -c 'cat /app/emails/*.txt'
```

Para começar do zero (apaga o banco e os e-mails): `docker compose down -v`.

### Opção 2: desenvolvimento local

Pré-requisitos: SDK do .NET 10, Node 20.19+ (ou 22) e Docker para o SQL Server.

```bash
docker compose up -d db                      # só o SQL Server, na porta 1433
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
| Domínio | DDD: aggregate `Lead`, value objects e eventos de domínio, sem dependência de pacotes |
| Persistência | EF Core 10 + SQL Server; outbox transacional para o evento de aceite |
| Frontend | React 19 + TypeScript estrito + Vite + TanStack Query |
| Testes | xUnit v3, Testcontainers, WebApplicationFactory, Vitest + Testing Library |

## Arquitetura

```
src/
  Leads.Domain          Lead (aggregate): Accept()/Decline(), regra de preço, eventos.
                        Money, Contact, Suburb, LeadId (value objects). Result + DomainError.
  Leads.Application     Features/Leads/: um arquivo por caso de uso (comando ou query +
                        validador + handler). Portas: ILeadRepository, IUnitOfWork,
                        ILeadQueries, IEmailSender.
  Leads.Infrastructure  EF Core (complex types, rowversion), migrations, seed, outbox
                        (interceptor + dispatcher + BackgroundService), FakeEmailSender.
  Leads.Api             Endpoints, mapeamento Result → ProblemDetails, composição.
web/                    SPA React.
tests/                  Um projeto de testes por camada.
```

As dependências apontam para dentro: Api → Infrastructure → Application → Domain.

### Fluxo do aceite

1. `POST /api/leads/{id}/accept` envia o comando `AcceptLeadCommand` pelo MediatR. O pipeline
   valida a entrada.
2. O handler carrega o `Lead` e chama `lead.Accept(now)`. O domínio garante que só um lead
   *New* é decidido, calcula o `AcceptedPrice` e registra o evento `LeadAccepted`.
3. No `SaveChanges`, um interceptor converte o evento numa linha da tabela `OutboxMessages`,
   **na mesma transação** da mudança de status. Não existe aceite gravado sem notificação
   pendente, nem notificação de um aceite que não foi gravado.
4. O `OutboxProcessor`, em segundo plano, publica o evento. O handler
   `NotifySalesOnLeadAccepted` monta o e-mail e o `FakeEmailSender` grava o arquivo.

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
  Duas decisões simultâneas sobre o mesmo lead esbarram no `rowversion` (concorrência
  otimista) e a segunda também recebe 409.
- **Outbox em vez de enviar o e-mail no handler**, pelos motivos do fluxo acima. A entrega é
  *at least once*. O `MessageId` do e-mail é estável por lead (`lead-{id}-accepted`), então
  uma reentrega sobrescreve o mesmo arquivo em vez de duplicar. O processador usa
  `UPDLOCK, READPAST` (pode rodar em mais de uma instância) e desiste de uma mensagem depois
  de `Outbox:MaxAttempts` falhas, guardando o erro para análise.
- **Erros esperados são `Result`, não exceções.** Exceção fica só para o inesperado e para a
  perda de corrida de concorrência, que vem da camada de dados.
- **Value objects como complex types do EF Core 10**: viram colunas da tabela `Leads`, com
  comparação por valor, sem tabelas extras.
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
