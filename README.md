# Lead Management — Desafio Full Stack .NET

SPA de gerenciamento de leads com duas abas:

- **Invited**: leads novos, com as ações *Accept* e *Decline*.
- **Accepted**: leads aceitos, com os dados de contato completos.

Ao aceitar um lead com preço **acima** de US$ 500,00, aplica-se 10% de desconto. O aceite
dispara uma notificação para `vendas@test.com`. O e-mail é falso: vira um arquivo `.txt`.

| Invited | Accepted |
|---|---|
| ![Aba Invited](docs/screenshots/invited.png) | ![Aba Accepted](docs/screenshots/accepted.png) |

## Diferenciais

Além do que o enunciado pede (abas, aceite com desconto, recusa e e-mail), a entrega inclui:

- **Event Sourcing completo, com event store próprio no SQL Server.** O `Lead` é remontado a
  partir dos seus eventos. A tabela de leitura é atualizada na mesma transação e pode ser
  refeita do zero com `rebuild-projections`. Os eventos não podem ser alterados nem apagados:
  um gatilho no banco recusa `UPDATE` e `DELETE`.
- **Concorrência tratada de verdade.** Se o mesmo lead for decidido duas vezes ao mesmo tempo,
  o índice único `(StreamId, Version)` barra a segunda decisão, que recebe 409 em vez de
  sobrescrever a primeira.
- **Notificação confiável.** O e-mail sai de uma assinatura com checkpoint, que só avança
  depois da entrega. Uma falha é repetida com espera crescente; depois de 10 falhas, o evento
  é estacionado, o `/health` avisa e `retry-parked` o reenvia. Uma repetição não duplica o
  e-mail.
- **DDD e CQRS com MediatR.** As regras ficam no domínio: o desconto acima de US$ 500 e a
  regra de que um lead só é decidido uma vez. Cada caso de uso tem seu arquivo, com validação
  no pipeline e erros como ProblemDetails (RFC 9457) com um `code` estável.
- **Testes contra SQL Server real.** Os testes de integração usam Testcontainers, com um banco
  novo por teste. A CI roda tudo a cada push e ainda sobe a stack completa em containers.
- **Segurança além do pedido.** A API conecta ao banco com privilégio mínimo, a rota de
  convidados não devolve telefone nem e-mail, e o nginx aplica CSP e limite de POSTs.
- **Pronto para crescer.** As listas usam paginação por cursor, a API não guarda estado e
  pode ter várias instâncias, e o front é organizado por funcionalidade, com a regra de
  dependência conferida no lint.

Os detalhes e o porquê de cada escolha estão em [Arquitetura](#arquitetura) e [Decisões](#decisões).

## Como executar

### Opção 1: tudo em containers (recomendado)

Pré-requisito: Docker com Compose.

```bash
docker compose up --build
```

Abra **http://localhost:3000**. O contrato da API fica em http://localhost:5080/openapi/v1.json.

O banco nasce com os leads das capturas do enunciado e mais um de US$ 750,00 (Daniel), para
mostrar o desconto. Se alguma porta estiver em uso (por exemplo, um SQL Server local na 1433):
`DB_PORT=14330 API_PORT=5081 WEB_PORT=3001 docker compose up --build`.

| Para | Comando |
|---|---|
| Ver os e-mails gerados | `docker compose exec api sh -c 'cat /app/emails/*.txt'` |
| Refazer a tabela de leitura a partir dos eventos | `docker compose exec api dotnet Leads.Api.dll rebuild-projections` |
| Reenviar notificações que esgotaram as tentativas | `docker compose exec api dotnet Leads.Api.dll retry-parked` |
| Começar do zero (apaga banco e e-mails) | `docker compose down -v` |

### Opção 2: desenvolvimento local

Pré-requisitos: SDK do .NET 10, Node 20.19+ (ou 22.13+) e Docker para o SQL Server.

```bash
docker compose up -d --wait db               # só o SQL Server; espera ele aceitar conexões
dotnet run --project src/Leads.Api           # API em http://localhost:5080 (migra e semeia)
cd web && npm install && npm run dev         # SPA em http://localhost:5173 (proxy de /api)
```

Os e-mails ficam em `src/Leads.Api/emails/`.

### Testes

```bash
dotnet test                 # domínio, aplicação, infraestrutura e API (precisa de Docker)
cd web && npm test          # frontend
```

Os testes de integração usam um SQL Server real (Testcontainers), com um banco novo por teste.
A CI roda tudo a cada push e ainda sobe a stack completa em containers.

## Arquitetura

.NET 10, Minimal APIs, MediatR e FluentValidation, EF Core sobre SQL Server; React 19 com
TypeScript, Vite e TanStack Query.

```
src/
  Leads.Domain          O aggregate Lead, os value objects e os eventos. Sem dependências.
  Leads.Application     Um arquivo por caso de uso (comando ou query + validador + handler) e
                        as portas que a infraestrutura implementa.
  Leads.Infrastructure  EventStore/ (eventos), ReadModel/ (tabela de leitura), Subscriptions/
                        (entrega das notificações), migrations e e-mail falso.
  Leads.Api             Endpoints, erros como ProblemDetails e comandos de manutenção.
web/src/
  app/                  Casca da SPA: entrada, providers e as abas.
  features/leads/       Tudo de leads (chamadas à API, hooks, cartões, painéis); o resto do
                        app só importa pelo index.ts.
  shared/               Cliente HTTP, componentes de UI e formatação, sem saber de leads.
tests/                  Um projeto de testes por camada.
```

As dependências apontam para dentro: Api → Infrastructure → Application → Domain. No front,
app → features → shared, e o lint (oxlint `no-restricted-imports`) barra o sentido contrário.

### O que acontece num aceite

1. `POST /api/leads/{id}/accept` envia `AcceptLeadCommand` pelo MediatR.
2. O handler remonta o `Lead` a partir dos seus eventos e chama `lead.Accept(now)`. O domínio
   confere se ele ainda é *New*, calcula o preço e emite `LeadAccepted`.
3. O evento é gravado e, **na mesma transação**, a tabela de leitura `Leads` é atualizada.
4. Em segundo plano, a assinatura `notifications` lê o evento e envia o e-mail. Ela só avança
   depois da entrega.

### Endpoints

| Método | Rota | Resposta |
|---|---|---|
| GET | `/api/leads/invited?cursor=&limit=` | 200: página de leads *New*, **sem** telefone e e-mail |
| GET | `/api/leads/accepted?cursor=&limit=` | 200: página de aceitos, com contato e o preço cobrado |
| POST | `/api/leads/{id}/accept` | 204; 404 se não existe; 409 se já foi decidido |
| POST | `/api/leads/{id}/decline` | 204; 404; 409 |

As listas vêm dos mais recentes para os mais antigos, como `{ items, nextCursor }`, com 20 por
página (máximo 100). Entrada inválida devolve 400. Os erros de negócio e de validação são
ProblemDetails (RFC 9457) com um `code` estável, como `Lead.NotPending`.

## Segurança

- **Banco com privilégio mínimo.** O serviço `migrate` roda uma vez, como administrador, e
  termina. A API conecta como `leads_app`, que não muda o schema nem altera, apaga ou trunca
  eventos. Um gatilho recusa `UPDATE` e `DELETE` de eventos até para o administrador.
- **Contato protegido na API**, não só na tela: a rota de convidados não devolve telefone nem
  e-mail.
- **Borda.** O nginx aplica CSP e outros cabeçalhos de segurança, não deixa guardar respostas
  da API em cache e limita os POSTs por endereço IP (5 por segundo, rajada de 20; além disso, 429).
  Atrás de outro proxy, todos chegariam com o mesmo IP e dividiriam a cota: seria preciso
  configurar `set_real_ip_from` e `real_ip_header` no nginx, confiando só naquele proxy.
- **Exposição.** As portas só abrem em `127.0.0.1` e os containers da API e da web não rodam
  como root.
- **Senhas.** As do `docker-compose.yml` e do `appsettings.Development.json` valem só para os
  containers locais descartáveis (troque com `MSSQL_SA_PASSWORD` e `LEADS_APP_PASSWORD`). Em
  produção, viriam de um cofre de segredos.

### Autenticação: fora do escopo, obrigatória antes de publicar

O enunciado não pede login, e a API **não tem autenticação: não a exponha à internet como
está**. Em produção:

1. A API validaria tokens JWT de um provedor OIDC (Entra ID, Keycloak, Auth0), sem guardar senhas.
2. Todo o grupo `/api/leads` exigiria um usuário autenticado, com permissões separadas para
   consultar e para decidir leads.
3. O usuário que decidiu entraria nos eventos `LeadAccepted` e `LeadDeclined`, para auditoria.
4. O tráfego seria só HTTPS, terminado no proxy.

## Escalabilidade

- **Leitura:** paginação por cursor servida por índice. Com offset, um lead que saísse da lista
  faria a próxima página pular outro.
- **API:** sem estado e sem migração na subida, pode ter várias instâncias. Só uma por vez
  entrega notificações (`UPDLOCK, READPAST`), sem coordenação extra. O e-mail falso grava em
  disco local; um provedor real eliminaria isso.
- **Notificações:** uma falha é repetida com espera crescente (2 s, 4 s, 8 s… até 5 min). Depois
  de 10 falhas (uns 13 minutos), o evento é estacionado para não prender os seguintes, e
  `retry-parked` o reenvia. Enquanto houver algum estacionado, `/health` responde `Degraded`
  (ainda 200), para um monitor avisar.
- **Com um provedor de e-mail real:** cada evento é confirmado em sua própria transação, que fica
  aberta durante o envio. O envio precisaria de um timeout curto, e o provedor teria de descartar
  repetições pelo `MessageId`, porque uma queda entre enviar e confirmar repete aquele e-mail.
- **Escrita, o limite conhecido:** as gravações de eventos são serializadas por uma trava
  (`sp_getapplock`), para que a assinatura nunca pule um evento confirmado fora de ordem. As
  transações são curtas e as decisões são humanas, então a simplicidade compensa. Se a escrita
  virar gargalo, o caminho é trocar a trava por uma leitura que espere as transações abertas
  (`rowversion` com `MIN_ACTIVE_ROWVERSION()`).

## Decisões

- **.NET 10 (LTS) em vez do .NET 6.** O .NET 6 está sem suporte desde 12/11/2024. A troca foi
  combinada com o avaliador.
- **Event Sourcing com event store próprio.** Está no enunciado como item superavançado, e o SQL
  Server + EF pedidos bastam para ele. Para um CRUD deste tamanho sem essa exigência, uma tabela
  com o status seria mais simples e suficiente.
- **Tabela de leitura atualizada na mesma transação**, não depois: um cartão aceito nunca
  "volta" para Invited num refresh. Ela é descartável e pode ser refeita a partir dos eventos.
- **Eventos antigos precisam continuar legíveis.** O nome do evento é o da classe, e os value
  objects são relidos pelas suas fábricas. Renomear um evento ou endurecer uma validação exigiria
  antes uma conversão dos eventos já gravados.
- **"Acima de US$ 500" é estritamente maior:** US$ 500,00 não tem desconto, US$ 500,01 tem. O
  resultado é arredondado para centavos, com meio centavo para cima.
- **O preço ofertado não é sobrescrito.** O cobrado fica em `AcceptedPrice`, e é ele que a aba
  Accepted mostra.
- **Um lead só é decidido uma vez.** De duas decisões simultâneas, o índice único
  `(StreamId, Version)` barra a segunda, que recebe 409.
- **A entrega do e-mail pode se repetir, mas aqui não duplica:** o `MessageId` é fixo por lead, e
  o reenvio sobrescreve o mesmo arquivo.
- **"Notes" da aba Accepted** foi tratado como a descrição do lead, que é o que aparece na captura.
- **Datas no fuso de quem vê.** Os exemplos foram criados em horário australiano; por isso, no
  Brasil, a hora difere da captura do enunciado.
- **MediatR 12.5:** a partir da versão 13 ele exige licença comercial.
