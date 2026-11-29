[![CI](https://github.com/vinybisol/bills-backend/actions/workflows/ci.yml/badge.svg)](https://github.com/vinybisol/bills-backend/actions/workflows/ci.yml)
[![CD-DEV](https://github.com/vinybisol/bills-backend/actions/workflows/cd-dev.yml/badge.svg?branch=develop)](https://github.com/vinybisol/bills-backend/actions/workflows/cd-dev.yml)
[![CD-PROD](https://github.com/vinybisol/bills-backend/actions/workflows/cd-prod.yml/badge.svg?branch=main)](https://github.com/vinybisol/bills-backend/actions/workflows/cd-prod.yml)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Last Commit](https://img.shields.io/github/last-commit/vinybisol/bills-backend)
![Issues](https://img.shields.io/github/issues/vinybisol/bills-backend)
![Top Language](https://img.shields.io/github/languages/top/vinybisol/bills-backend)
![License](https://img.shields.io/github/license/vinybisol/bills-backend)


# Bills Backend

Um backend simples e robusto para gerenciamento de orçamento pessoal, construído com .NET 10 e PostgreSQL.

## ✨ O que ele faz

- Gera projeções automáticas de lançamentos recorrentes a partir de moldes ativos.
- Mantém histórico de cobranças e pagamentos com controle de imutabilidade para entradas pagas/recebidas.
- Recalcula valores a partir de um mês definido, atualizando apenas lançamentos futuros não pagos.
- Apresenta dashboards mensais e anuais com saldos previstos, realizados e valores a receber.
- Controla valores "a receber" de terceiros diretamente nos lançamentos, com marcação em lote e histórico.
- Integra autenticação via JWT do Firebase e provisiona o usuário interno no primeiro acesso.

## 🚀 Por que usar

- Foco em fluxo financeiro realista: pagamentos, recebimentos e projeções são tratados separadamente.
- Regras de negócio preservam histórico e evitam alterações indevidas em lançamentos concluídos.
- Projetado para ser usado com um frontend leve ou automações que precisem de dados financeiros confiáveis.

## 🧪 Testes

- NUnit 4 + NSubstitute no Microsoft.Testing.Platform (MTP, via `global.json`); versões centralizadas em `Directory.Packages.props`.
- Unitários (sem banco): um projeto por camada em `tests/UnitTests/` (`Domain.UnitTests`, `Application.UnitTests`, `Api.UnitTests`, `Data.UnitTests`). Ex.: `dotnet test --project tests/UnitTests/Application.UnitTests`.
- Integração (PostgreSQL real, Respawn por fixture, sem paralelismo): projeto único `tests/IntegrationTests/Api.IntegrationTests`. Ex.: `dotnet test --project tests/IntegrationTests/Api.IntegrationTests --filter FullyQualifiedName~MeEndpointTests` (setup do banco em `CLAUDE.md`, seção "Setup local de testes").
- Com MTP, use sempre `--project` para filtrar; `dotnet test` na raiz roda a suíte completa.

## 📁 Arquitetura

Clean Architecture — dependências apontam para dentro (`Api` → `Application` → `Domain`; `Data` implementa as abstrações de `Application`):

- `src/Domain` – entidades, enums, `Result`/`Error` e cálculos puros (`Calculations/`).
- `src/Application` – serviços (regras de negócio) que retornam `Result`, abstrações de repositório/`IUnitOfWork` e DTOs.
- `src/Data` – EF Core (`AppDbContext` com filtro global por owner), repositórios, `UnitOfWork` e migrations.
- `src/Api` – endpoints Minimal API finos, contratos de request, `UserEndpointFilter` (JWT do Firebase → `app_user` provisionado just-in-time) e o mapeamento `Result` → HTTP (`ProblemDetails`/`ValidationProblem`).

Detalhes e o padrão para novas features em `CLAUDE.md` (seção "Arquitetura").

## 📌 Documentação

- `docs/arquitetura.md` — camadas, árvore de pastas, fluxo da requisição, mapa feature → endpoint/serviço/repositório, como adicionar uma feature.
- `docs/testes.md` — estrutura dos projetos de teste (NUnit/MTP), infra de integração, comandos.
- `docs/api.md` — contratos e endpoints.
- `docs/dominio.md` — regras e conceitos do domínio.
- `docs/schema.md` — modelo de dados e schema.
- `docs/decisoes.md` — índice das ADRs (as regras do projeto), decisões específicas e pendências código × ADR.
- `CHANGELOG.md` — mudanças observáveis por versão (Keep a Changelog; versão = tag anotada `vX.Y.Z`, SemVer).

## 🔀 Fluxo de trabalho

- Branches: `feature/<nome>` a partir de `develop` (squash no merge); `hotfix/<nome>` a partir de `main`; `develop` → `main` e back-merge `main` → `develop` sempre com merge commit.
- PR com mudança observável pelo consumidor adiciona a entrada em `CHANGELOG.md` › `[Unreleased]`.
- Releases: tag anotada `vX.Y.Z` no `main` (SemVer escolhido pelas categorias do changelog). Detalhes em `CLAUDE.md` › "Git flow" e "Changelog, versão e release".

## ⚙️ Configuração por ambiente

O `src/Api/appsettings.json` versionado só contém valores comuns a todos os ambientes. Tudo que muda por ambiente (ou é segredo) é **obrigatório** e validado na subida (ADR 4): faltando ou inválido, a API **não sobe**.

| Chave | Variável de ambiente | Descrição |
|---|---|---|
| `ConnectionStrings:Neon` | `ConnectionStrings__Neon` | Connection string do PostgreSQL (Neon: string do **pooler**, URI com SSL). Segredo. |
| `SharedPages:Secret` | `SharedPages__Secret` | Segredo dos links compartilhados. Segredo; um valor forte e distinto por ambiente. |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, ... | Origens do frontend liberadas por CORS: `scheme://host[:port]`, sem curinga, caminho ou barra final. |

- **Local:** copie `src/Api/appsettings.Development.example.json` para `src/Api/appsettings.Development.json` (git-ignored) e ajuste. O frontend Angular roda em `http://localhost:4200`.
- **Azure App Service (dev e prod):** defina as variáveis acima nas configurações do App Service. Em dev, `Cors__AllowedOrigins__0=http://localhost:4200` (o frontend de dev roda na máquina local). O modelo `src/Api/appsettings.Production.example.json` lista as chaves.
- Arquivos `appsettings.<Ambiente>.json` e `*.example.json` **nunca** são publicados nem entram na imagem Docker (`Api.csproj`/`.dockerignore`): o deploy leva só o `appsettings.json`.

## 🛠️ Execução local

**Com Docker (aplicação + PostgreSQL local, ambiente `Production`):**

1. `docker compose up -d --build` — sobe o banco `bills_dev` (porta 5433 no host, volume persistente) e a API em `http://localhost:8080`. Credenciais e segredos locais já estão fixos no `compose.yml`.
2. Aplique as migrations manualmente (a aplicação não migra no startup — ADR 6):
   `NEON_CONNECTION_STRING="Host=localhost;Port=5433;Database=bills_dev;Username=postgres;Password=postgres" dotnet ef database update --project src/Data --configuration Release`
3. Confira `http://localhost:8080/api/v1/health/ready`. `docker compose down` para (mantém os dados; `-v` apaga o volume).

O frontend Angular local (`ng serve`, `http://localhost:4200`) é liberado por CORS via `Cors__AllowedOrigins__0` no `compose.yml` (obrigatória — sem ela a API não sobe). Para outra origem, altere essa variável — a política continua sem curinga e sem credenciais.

A imagem (`Dockerfile`) usa bases fixadas por digest, roda como usuário não-root e recebe a versão por `--build-arg VERSION=X.Y.Z` (padrão `0.0.0-local`). Para o banco dos testes de integração use `compose.test.yml` (ver `CLAUDE.md` › "Setup local de testes").

**Sem Docker:**

1. Configure o PostgreSQL para desenvolvimento (ou suba só o banco: `docker compose up -d db`, porta 5433).
2. Copie `src/Api/appsettings.Development.example.json` para `src/Api/appsettings.Development.json` e ajuste (ver "Configuração por ambiente").
3. Aplique as migrations manualmente: `dotnet ef database update --project src/Data` (pela ADR 6 a aplicação não deve migrar no startup; hoje ainda migra em Development — #87).
4. Execute a API com `dotnet run --project src/Api/Api.csproj`.

> Este README é apenas um resumo para começar. Consulte `CLAUDE.md` e `docs/` para detalhes do projeto.
