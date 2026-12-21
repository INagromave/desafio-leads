# Lead Management — Desafio Full Stack .NET

SPA de gerenciamento de leads com duas abas:

- **Invited** — leads novos, com as ações *Accept* e *Decline*.
- **Accepted** — leads aceitos, com os dados de contato completos.

Ao aceitar um lead com preço acima de US$ 500,00, aplica-se 10% de desconto; o aceite
dispara uma notificação por e-mail (falsa, gravada em arquivo) para `vendas@test.com`.

## Stack

| Camada | Tecnologia |
|---|---|
| API | .NET 10 (LTS) — Minimal APIs, OpenAPI nativo |
| Aplicação | CQRS com MediatR 12.x (licença Apache 2.0) + FluentValidation |
| Domínio | DDD — aggregate `Lead`, value objects, eventos de domínio |
| Persistência | EF Core + SQL Server, outbox para o evento de aceite |
| Frontend | React + TypeScript + Vite + TanStack Query |
| Testes | xUnit, Testcontainers, Vitest + Testing Library |

## Estrutura

```
src/
  Leads.Domain          aggregate Lead, LeadStatus, Money, Contact, evento LeadAccepted
  Leads.Application     Features/Leads/* — comandos e queries (vertical slices)
  Leads.Infrastructure  EF Core, migrations, seed, outbox, FakeEmailService
  Leads.Api             endpoints REST, ProblemDetails
web/                    SPA React
tests/                  testes de domínio, aplicação e integração
```

## Como executar

_Em construção._

## Decisões

- **.NET 10 (LTS) em vez do .NET 6 pedido no enunciado** — o .NET 6 está sem suporte desde
  12/11/2024; a troca foi combinada com o avaliador. O .NET 10 tem suporte até 14/11/2028.

_Demais decisões em construção._
