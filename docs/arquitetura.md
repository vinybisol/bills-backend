# Arquitetura

Clean Architecture em 4 projetos. Dependências apontam **para dentro**:

```
            ┌──────────────┐
            │     Api      │  Minimal API, filtros, contratos de request, composition root
            └──────┬───────┘
                   │ referencia
          ┌────────▼────────┐        ┌──────────────┐
          │   Application   │◄───────│     Data     │  EF Core, repositórios, migrations
          └────────┬────────┘        └──────┬───────┘
                   │                        │
            ┌──────▼────────────────────────▼──┐
            │              Domain              │  entidades, Result, cálculos puros
            └──────────────────────────────────┘
```

- `Domain` não depende de nenhum projeto.
- `Application` depende só de `Domain`. Não conhece EF Core nem HTTP.
- `Data` implementa as abstrações de `Application` (repositórios, `IUnitOfWork`).
- `Api` referencia `Application` e `Data`; o uso de `Data` fica no `Program.cs` (composition root), para registrar DI. (Hoje também roda `IMigrationService` em Development, o que a ADR 6 proíbe — pendência #87.)
- A ADR 1 exige verificação por testes de arquitetura no CI; a implementação dessa garantia está pendente (#88). A orquestração atual no `SharedBillsEndpoint` também é legado dessa pendência, não padrão para novas features.

Por quê: ver `docs/decisoes.md` (índice das ADRs; ADR 1 = Clean Architecture, ADRs 2/3/9 = contrato HTTP).

## Estrutura de pastas

```
BillsBackend.slnx
Directory.Packages.props          # versões de pacotes (Central Package Management)
global.json                       # dotnet test usa Microsoft.Testing.Platform
nuget.config                      # restore só do nuget.org
src/
├─ Domain/
│  ├─ Abstractions/
│  │  ├─ Result.cs                # Result, Result<T>, Error, ValidationError, ErrorType
│  │  └─ Filters/ICurrentOwner.cs # owner da requisição (app_user.id)
│  ├─ Calculations/               # funções puras (sem banco/HTTP)
│  │  ├─ EntryCalculations.cs     # effective, myShare, receivable, período, variação
│  │  ├─ EntryAggregations.cs     # totais, recebíveis, agregação por categoria/mês
│  │  ├─ BalanceCalculations.cs   # saldos otimista / pior caso / realizado
│  │  ├─ BillHistoryCalculations.cs
│  │  ├─ BillRecalculation.cs     # reajuste só em não pagos
│  │  └─ ProjectionCalculations.cs
│  ├─ Entities/                   # AppUser, Category, Person, PersonAccessLink,
│  │                              # Bill, Income, BillEntry, IncomeEntry
│  ├─ Enums/                      # BillKindEnum, IncomeKindEnum
│  └─ Infrastructures/            # ConnectionStringsOptions, SharedPagesOptions (IOptions)
├─ Application/
│  ├─ Abstractions/
│  │  ├─ Services/                # IXService (contratos públicos dos casos de uso)
│  │  ├─ Repositories/            # IXRepository, IUnitOfWork, Strategies/IPagedQuery
│  │  └─ Exceptions/              # UniqueConstraintViolationException
│  ├─ DTOs/
│  │  ├─ Services/                # DTOs de saída (XDto)
│  │  └─ PagedQueryDto.cs
│  ├─ Services/                   # XService (internal sealed) + EntryValidation
│  └─ DependencyInjection/Register.cs   # RegisterApplications
├─ Data/
│  ├─ Contexts/                   # AppDbContext (filtros globais), MigrationService,
│  │                              # NeonConnectionString
│  ├─ Repositories/               # XRepository (internal sealed), UnitOfWork
│  ├─ Migrations/                 # EF Core (nunca alterar migration aplicada)
│  └─ DependencyInjection/Register.cs   # RegisterData
└─ Api/
   ├─ Program.cs                  # composition root, auth, CORS, grupo /api/v1
   ├─ Endpoints/                  # XEndpoints.cs — um arquivo por feature
   ├─ Contracts/                  # records de request (e respostas exclusivas da Api)
   ├─ Filters/                    # UserEndpointFilter, CurrentOwner
   ├─ Identity/                   # FirebaseAuthOptions, FirebaseClaims
   ├─ Cors/                       # FrontendCorsOptions (origens permitidas, Cors:AllowedOrigins)
   ├─ Versioning/                 # AppVersion (versão injetada pelo build, exposta no /health/live)
   └─ Extensions/ResultExtensions.cs    # Result → IResult (ProblemDetails)
tests/
├─ Directory.Build.props          # config comum de testes (NUnit + MTP + coverage)
├─ UnitTests/                     # um projeto por camada — ver docs/testes.md
└─ IntegrationTests/Api.IntegrationTests/
```

## Fluxo de uma requisição

```
HTTP ──► ForwardedHeaders ──► ExceptionHandler* ──► HSTS* ──► StatusCodePages ──► autenticação/autorização
     ──► UserEndpointFilter (provisiona app_user e define owner)
     ──► Endpoint ──► XService ──► IXRepository ──► AppDbContext
                         └── Result<T> ──► Endpoint/ToHttpResult ──► resposta
```

O diagrama resume uma rota autenticada com provisioning; omite CORS e rate limiting. Health anônimo não provisiona usuário. No compartilhamento anônimo, o endpoint hoje define o owner após validar o link e chama `ReceivablesService` (#88).

**HTTPS e HSTS** (`Program.cs`): o App Service termina o TLS e repassa HTTP com `X-Forwarded-Proto`; `UseForwardedHeaders` confia só no esquema (não em IP/host), de qualquer proxy. `UseHsts()` (*só fora de Development*) envia `Strict-Transport-Security` apenas em HTTPS para hosts não loopback. Não há redirecionamento HTTP→HTTPS na API; fica a cargo do "HTTPS Only" do App Service.

0. **Erros → ProblemDetails** (`Program.cs`): `AddProblemDetails` preenche `instance` (caminho) e `traceId`. `UseExceptionHandler()` (*só fora de Development*) trata exceções; `UseStatusCodePages()` dá corpo aos erros sem resposta própria. Formato, diagnóstico Development e demais desvios atuais estão em [API — Contrato de erro](api.md#contrato-de-erro-rfc-9457).
1. **Autenticação**: `JwtBearer` valida o token do Firebase (issuer/audience do projeto). Todo o grupo `/api/v1` exige autorização, exceto rotas marcadas `AllowAnonymous`.
2. **`UserEndpointFilter`**: lê o `firebase_uid` das claims, chama `IUserProvisioningService.GetOrCreateAsync` (cria o `app_user` no primeiro acesso) e grava o id interno em `ICurrentOwner`. Sem uid → 401. É o **único** lugar da Api que lê claims.
3. **Endpoint**: recebe request, serviço e `CancellationToken`; chama o serviço e devolve `result.ToHttpResult()` (ou `Results.Created` na criação).
4. **Serviço** (`Application`): deve validar a entrada, aplicar as regras de negócio usando entidades e `Domain/Calculations` e retornar `Result`/`Result<T>`, sem lançar exceção por erro de negócio. Grava via `IUnitOfWork.SaveChangesAsync`. O tratamento atual de tokens inválidos ainda pode resultar em 500; ver débitos em [decisões](decisoes.md).
5. **Repositório** (`Data`): consultas EF. O `AppDbContext` aplica filtro global `OwnerId == ICurrentOwner.Id` (e `Active` nos moldes/cadastros). Consultas de leitura podem projetar direto para DTO.
6. **`UnitOfWork`** traduz violação de UNIQUE do Postgres (`23505`) em `UniqueConstraintViolationException`. O serviço deve tratar o conflito esperado; projeção e criação de lançamentos já o convertem em 409. A tradução no `UnitOfWork` não garante, sozinha, resposta 409 para toda escrita.

> ⚠️ `IgnoreQueryFilters()` desliga **todos** os filtros globais da consulta, inclusive o de owner. Quando for necessário (ex.: resolver nome de molde/pessoa desativado), filtre `OwnerId` explicitamente.

## Contrato HTTP (`ResultExtensions.ToHttpResult`)

| Resultado do serviço | HTTP |
|---|---|
| `Result` sucesso | 204 |
| `Result<T>` sucesso | 200 + corpo |
| `Result<IEnumerable<T>>` sucesso | 200 + array, **inclusive vazio (`[]`)** — ADR 9. ⚠️ Hoje ainda 204 se vazio (#86) |
| Criação (no endpoint) | 201 + `Location` |
| `ValidationError` | 400 `ValidationProblem` (`errors` por campo) |
| `Error.Validation` (erro simples, sem campo) | 400 `ProblemDetails` (`code` = `Error.Validation`, sem `errors`) |
| `Error.NotFound` | 404 `ProblemDetails` |
| `Error.Conflict` (duplicado, lançamento congelado) | 409 `ProblemDetails` |
| `Error.Unauthorized` / `Error.Forbidden` | 401 / 403 `ProblemDetails` |
| Outros | 500 `ProblemDetails` |
| Exceção não tratada (exception handler, fora de Development) | 500 `ProblemDetails` genérico |
| 4xx/5xx sem corpo do framework (status code pages) | `ProblemDetails` com o status |

Esta tabela descreve o adaptador e os middlewares, não garante conformidade de toda resposta. Readiness 503 ainda devolve relatório JSON, divergindo da ADR 3; diagnóstico Development e tratamento de tokens inválidos também têm débitos em [decisões](decisoes.md). Campos públicos, códigos e adequação de `type`/`instance` (#90): [API — Contrato de erro](api.md#contrato-de-erro-rfc-9457).

## Mapa das features

| Feature | Endpoint (`src/Api/Endpoints`) | Serviço (`src/Application/Services`) | Repositórios (`src/Data/Repositories`) |
|---|---|---|---|
| Health / Me | `UserEndpoints` | `AppUserService`, `UserProvisioningService` | `AppUserRepository` |
| Health (readiness) | `HealthEndpoints` (anônimo) | `HealthService` | `HealthRepository` |
| Categorias | `CategoryEndpoints` | `CategoryService` | `CategoryRepository` |
| Pessoas | `PersonEndpoints` | `PersonService` | `PersonRepository` |
| Links de acesso | `PersonAccessLinksEndpoint` | `PersonAccessLinksService`, `SharedPagesTokenService` | `PersonAccessLinksRepository`, `PersonRepository` |
| Recebíveis compartilhados | `SharedBillsEndpoint` (anônimo, orquestração legada #88) | `PersonAccessLinksService`, `SharedPagesTokenService`, `ReceivablesService` | `PersonAccessLinksRepository`, `BillEntryRepository` |
| Receitas (molde) | `IncomeEndpoints` | `IncomeService` | `IncomeRepository` |
| Contas (molde), recálculo, histórico | `BillEndpoints` | `BillService` | `BillRepository`, `BillEntryRepository` |
| Projeção anual | `ProjectionEndpoints` | `ProjectionService` | `BillRepository`, `IncomeRepository`, `BillEntryRepository`, `IncomeEntryRepository` |
| Lançamentos | `EntryEndpoints` | `EntryService` (listagem), `BillEntryService`, `IncomeEntryService` | `BillEntryRepository`, `IncomeEntryRepository` |
| A receber | `ReceivablesEndpoints` | `ReceivablesService` | `BillEntryRepository`, `PersonRepository` |
| Dashboards | `DashboardEndpoints` | `DashboardService` | `BillEntryRepository`, `IncomeEntryRepository` |

## Como adicionar uma feature

Siga `CategoryEndpoints` → `CategoryService` → `CategoryRepository` como referência. Crie só o que o caso de uso precisa (ADR 1): nem toda feature toca todas as camadas, e abstração só em fronteira real.

1. **Domain**: entidade com estado encapsulado (construtor privado, factory `Create`, métodos de comportamento, soft delete via `Deactivate`). Lógica pura em `Calculations/`, recebendo instantes/datas por parâmetro (nunca lê o relógio — ADR 7). Testes em `Domain.UnitTests`.
2. **Repositório**: `IXRepository` em `Application/Abstractions/Repositories`; `XRepository` `internal sealed` em `Data/Repositories`; registrar em `RegisterData`. Repositório não comita (ADR 5). Se a entidade for nova, mapear no `AppDbContext` (snake_case + filtro por owner) e gerar migration (aplicada pelo CD, nunca no startup — ADR 6).
3. **Serviço**: `IXService` em `Application/Abstractions/Services`; `XService` `internal sealed` com construtor primário (`IXRepository`, `ICurrentOwner`, `TimeProvider`, `IUnitOfWork`); retorna `Result<XDto>`; DTO em `Application/DTOs/Services`; registrar em `RegisterApplications`. Configuração nova = `IOptions<T>` validado no startup (ADR 4). Testes com NSubstitute em `Application.UnitTests`.
4. **Endpoint**: `XEndpoints.cs` com `group.MapGroup("/x").AddEndpointFilter<UserEndpointFilter>()`; request em `Api/Contracts`; encadear o `MapXEndpoints()` em `Program.cs`. Listagem → 200 com array, inclusive vazio (ADR 9).
5. **Integração**: `Api.IntegrationTests/Endpoints/XEndpointTests.cs` herdando `IntegrationTestBase`.
6. **Docs**: `docs/api.md` (contrato) e, se houver regra nova, `docs/dominio.md`. Mudança observável pelo consumidor → entrada em `CHANGELOG.md` › `[Unreleased]` (ADR 12).
