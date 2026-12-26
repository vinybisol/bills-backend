[![CI](https://github.com/vinybisol/bills-backend/actions/workflows/ci.yml/badge.svg)](https://github.com/vinybisol/bills-backend/actions/workflows/ci.yml)
[![CD-DEV](https://github.com/vinybisol/bills-backend/actions/workflows/cd-dev.yml/badge.svg?branch=develop)](https://github.com/vinybisol/bills-backend/actions/workflows/cd-dev.yml)
[![CD-PROD](https://github.com/vinybisol/bills-backend/actions/workflows/cd-prod.yml/badge.svg)](https://github.com/vinybisol/bills-backend/actions/workflows/cd-prod.yml)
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

- NUnit + NSubstitute no Microsoft.Testing.Platform (MTP, via `global.json`); versões exatas centralizadas em `Directory.Packages.props`. NUnit deve acompanhar a versão estável mais recente compatível, sem `latest` ou ranges.
- Unitários (sem banco): um projeto por camada em `tests/UnitTests/` (`Domain.UnitTests`, `Application.UnitTests`, `Api.UnitTests`, `Data.UnitTests`). Ex.: `dotnet test --project tests/UnitTests/Application.UnitTests`.
- Integração (PostgreSQL real, Respawn por fixture, sem paralelismo): projeto único `tests/IntegrationTests/Api.IntegrationTests`. Ex.: `dotnet test --project tests\IntegrationTests\Api.IntegrationTests --filter FullyQualifiedName~MeEndpointTests` ([setup do banco](docs/testes.md#banco-para-integração)).
- Com MTP, use sempre `--project` para filtrar; `dotnet test` na raiz roda a suíte completa.

## 📁 Arquitetura

Clean Architecture — dependências apontam para dentro (`Api` → `Application` → `Domain`; `Data` implementa as abstrações de `Application`):

- `src/Domain` – entidades, enums, `Result`/`Error` e cálculos puros (`Calculations/`).
- `src/Application` – serviços (regras de negócio) que retornam `Result`, abstrações de repositório/`IUnitOfWork` e DTOs.
- `src/Data` – EF Core (`AppDbContext` com filtro global por owner), repositórios, `UnitOfWork` e migrations.
- `src/Api` – endpoints Minimal API finos, contratos de request, `UserEndpointFilter` (JWT do Firebase → `app_user` provisionado just-in-time) e o mapeamento `Result` → HTTP (`ProblemDetails`/`ValidationProblem`).

Detalhes e o padrão para novas features em [Arquitetura](docs/arquitetura.md).

## 📌 Documentação

- `docs/arquitetura.md` — camadas, árvore de pastas, fluxo da requisição, mapa feature → endpoint/serviço/repositório, como adicionar uma feature.
- `docs/testes.md` — estrutura dos projetos de teste (NUnit/MTP), infra de integração, comandos.
- `docs/api.md` — contratos e endpoints.
- `docs/dominio.md` — regras e conceitos do domínio.
- `docs/schema.md` — modelo de dados e schema.
- `docs/decisoes.md` — índice das ADRs (as regras do projeto), decisões específicas e pendências código × ADR.
- `docs/fluxo-git.md` — cola da sequência feature → develop → main → tag → back-merge e das proteções no GitHub.
- `CHANGELOG.md` — mudanças observáveis por versão (Keep a Changelog; versão = tag anotada `vX.Y.Z`, SemVer).

## 🔀 Fluxo de trabalho

- Branches: `feature/<nome>` a partir de `develop` (squash no merge); `hotfix/<nome>` a partir de `main`; `develop` → `main` e back-merge `main` → `develop` sempre com merge commit. Rulesets e o check `Branch policy` bloqueiam origens e métodos fora dessa regra; veja a [cola do fluxo](docs/fluxo-git.md).
- PR com mudança observável pelo consumidor adiciona a entrada em `CHANGELOG.md` › `[Unreleased]`.
- Releases: tag anotada `vX.Y.Z` no `main` (SemVer escolhido pelas categorias do changelog). A [skill release](.claude/skills/release/SKILL.md) concentra o procedimento; [decisões e pendências](docs/decisoes.md) distingue as regras da automação ainda não implementada.

## ⚙️ Configuração por ambiente

O `src/Api/appsettings.json` versionado só contém valores comuns a todos os ambientes. Tudo que muda por ambiente (ou é segredo) é **obrigatório** e validado na subida (ADR 4): faltando ou inválido, a API **não sobe**.

| Chave | Variável de ambiente | Descrição |
|---|---|---|
| `ConnectionStrings:Neon` | `ConnectionStrings__Neon` | Connection string do PostgreSQL (Neon: string do **pooler**, URI com SSL). Segredo. |
| `SharedPages:Secret` | `SharedPages__Secret` | Segredo dos links compartilhados. Segredo; um valor forte e distinto por ambiente. |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, ... | Origens do frontend liberadas por CORS: `scheme://host[:port]`, sem curinga, caminho ou barra final. |

- **Local:** copie `src/Api/appsettings.Development.example.json` para `src/Api/appsettings.Development.json` (git-ignored) e ajuste. O frontend Angular roda em `http://localhost:4200`.
- **Cloud Run:** configure as variáveis nos serviços `bills-backend-api-dev` e `bills-backend-api` e as conexões de migrations nos jobs `bills-backend-migration-dev` e `bills-backend-migration`, com bancos separados. Não registre segredos no repositório. O modelo `src/Api/appsettings.Production.example.json` lista as chaves da API.
- Arquivos `appsettings.<Ambiente>.json` e `*.example.json` **nunca** são publicados nem entram na imagem Docker (`Api.csproj`/`.dockerignore`): o deploy leva só o `appsettings.json`.

## 🛠️ Execução local

Pré-requisitos: SDK .NET compatível com `net10.0` e MTP, PostgreSQL e, para os comandos EF, `dotnet-ef` na versão exata de `Microsoft.EntityFrameworkCore.Design` em `Directory.Packages.props`. Confira com `dotnet ef --version`; se necessário, instale/atualize a ferramenta com `--version <versao-exata>`. O CI fixa o SDK do `Dockerfile`; o pinning do SDK local (`global.json`) está pendente na #94.

Os exemplos de configuração de variável abaixo usam **PowerShell**. Se Docker estiver no WSL, use `wsl -e docker ...` para os comandos Docker. Não é necessário mudar o banco-alvo dos comandos EF executados no host.

**Com Docker (aplicação + PostgreSQL local, ambiente `Production`):**

1. `docker compose up -d --build` — sobe o banco `bills_dev` (porta 5433 no host, volume persistente), aplica as migrations pelo container one-shot e inicia a API em `http://localhost:8080`. Credenciais e segredos locais já estão fixos no `compose.yml`.
2. Confira `http://localhost:8080/api/v1/health/ready` após a conclusão das migrations. `docker compose down` para os serviços e mantém o volume; remover o volume apaga os dados.

O frontend Angular local (`ng serve`, `http://localhost:4200`) é liberado por CORS via `Cors__AllowedOrigins__0` no `compose.yml` (obrigatória — sem ela a API não sobe). Para outra origem, altere essa variável — a política continua sem curinga e sem credenciais.

A imagem (`Dockerfile`) usa bases fixadas por digest, roda como usuário não-root e recebe a versão por `--build-arg VERSION=X.Y.Z` (padrão `0.0.0-local`), exposta em `/api/v1/health/live`. Para integração use o banco separado de `compose.test.yml`, conforme [Testes](docs/testes.md#banco-para-integração).

**Imagens para teste:** imagens da API e de migrations são publicadas no Artifact Registry pelo CD-DEV (tag `dev-<sha>`). Use o digest, não apenas a tag, ao selecionar uma imagem.

A imagem de migrations contém o `efbundle` self-contained e usa `ConnectionStrings__Neon` no ambiente do container, sem parâmetros de inicialização. Para Neon, configure uma conexão **direta, sem pooler**, com TLS e credenciais próprias para migrations; não grave nem imprima o segredo. A versão da aplicação é gravada no bundle e no label OCI `org.opencontainers.image.version`; `efbundle --version` informa a versão do EF Core. A integração do bundle à release aguarda validação no primeiro CD-PROD (#85).

**Deploy no Cloud Run:** o CD-DEV publica imagens identificadas pelo commit no Artifact Registry. O CD-PROD versionado publica imagens pela tag anotada e cria a GitHub Release **antes** da aprovação de `production`; aprovado, só promove as imagens já publicadas. Ele passa a valer após sua integração em `main`. Os CDs compõem os workflows reutilizáveis `_publish-images.yml`, `_deploy-cloud-run.yml` e `_github-release.yml`. Ambos os CDs executam o CI e, no deploy, o job de migrations antes de implantar uma revisão candidata sem tráfego; a revisão só é promovida após conferir liveness, versão e readiness.

Os workflows leem a infraestrutura de variáveis do GitHub (não são segredos), validadas no início de cada etapa; faltando alguma, a execução falha:

| Escopo | Variáveis |
|---|---|
| Repositório | `GCP_PROJECT_ID`, `GCP_REGION`, `GCP_WIF_PROVIDER`, `GCP_SERVICE_ACCOUNT`, `GAR_REGISTRY` (`<host>/<projeto>/<repositório>`) |
| Environments `development` e `production` | `CLOUD_RUN_SERVICE`, `CLOUD_RUN_MIGRATION_JOB`; opcionalmente `GCP_SERVICE_ACCOUNT`, que substitui a do repositório no deploy |

Os serviços e jobs devem existir, com configuração e permissões já provisionadas. Uma falha interrompe o fluxo; se a migration falhar, investigue o estado do banco antes de uma nova tentativa. O primeiro deploy de produção no Cloud Run ainda precisa ser validado.

**Sem Docker:**

1. Configure o PostgreSQL para desenvolvimento (ou suba só o banco: `docker compose up -d db`, porta 5433).
2. Copie `src/Api/appsettings.Development.example.json` para `src/Api/appsettings.Development.json` e ajuste (ver "Configuração por ambiente").
3. Aplique as migrations conforme [Migrations locais](#migrations-locais). Pela ADR 6 a aplicação não deve migrar no startup; hoje ainda migra em Development (#87).
4. Execute a API com `dotnet run --project src\Api\Api.csproj`.

### Migrations locais

Restaure a ferramenta local fixada com `dotnet tool restore`. O tooling EF monta o contexto pelo host da API (`--startup-project src\Api`), com a mesma configuração da aplicação: `ConnectionStrings:Neon`, normalizada como no runtime (aceita URI do Neon). Sem `ASPNETCORE_ENVIRONMENT`, o tooling usa `Development`, ou seja, o `src/Api/appsettings.Development.json`:

```powershell
dotnet ef database update --project src\Data --startup-project src\Api
```

Para outro banco, sobrescreva a configuração na sessão PowerShell. Para o `bills_dev` do Compose:

```powershell
$env:ConnectionStrings__Neon = 'Host=localhost;Port=5433;Database=bills_dev;Username=postgres;Password=postgres'
dotnet ef database update --project src\Data --startup-project src\Api
```

`--connection "<string>"` também troca o banco-alvo, mas exige formato chave-valor (não passa pela normalização de URI) e não dispensa `ConnectionStrings:Neon`, validada ao montar o host. Antes de executar, confirme host, porta e nome do banco-alvo, sem imprimir credenciais; `dotnet ef dbcontext info --project src\Data --startup-project src\Api` mostra o destino. Não use o banco de testes como banco de desenvolvimento.

No desenvolvimento sem Docker, migrations locais são manuais; o Compose com ambiente `Production` simula o deploy e aplica migrations antes da API. Ambientes compartilhados usam o CD (ADR 6). Falha exige parar e investigar, sem rollback automático. Para consultar o schema físico, gere SQL das migrations **somente quando pertinente**, conforme [Schema](docs/schema.md); não há DDL manual ou artefato SQL mantido no repositório.

> Guias humanos estão em `docs/`; `CLAUDE.md` contém apenas as instruções de trabalho dos agentes.
