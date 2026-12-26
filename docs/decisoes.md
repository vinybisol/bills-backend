# Decisões de arquitetura (por quê)

As decisões gerais vivem no repositório de **ADRs**, acessível pelo MCP `adrs`. Este índice explica sua aplicação local; não substitui o texto das ADRs. Código novo segue as regras. Divergências abaixo são pendências, não exceções aceitas.

## Índice das ADRs

| ADR | Decisão | Aplicação e estado atual |
|---|---|---|
| 1 | Clean Architecture | Quatro camadas; [arquitetura](arquitetura.md). Testes de dependências e orquestração de `SharedBillsEndpoint` pendentes (#88). |
| 2 | Result para falhas esperadas | `Domain/Abstractions/Result.cs` e serviços de Application. |
| 3 | Erros em RFC 9457 ProblemDetails | [Contrato HTTP](api.md). Alinhamento de `type`/`instance`/`code` pendente (#90); readiness e diagnóstico Development também precisam de triagem. |
| 4 | Configuração validada no startup | `IOptions<T>` validado na subida. Chaves e modelos por ambiente no [README](../README.md). |
| 5 | Repositórios e Unit of Work | Contratos em Application, implementação EF em Data; serviço controla o commit. |
| 6 | Migrations no CD | Migrations versionadas em Data; desenvolvimento local manual (exceto Compose de simulação Production). Remoção do startup (#87), bundle de release (#83) e fluxo de deploy Docker (#97) pendentes. |
| 7 | Relógio injetável e fuso explícito | `TimeProvider` e `FixedTimeProvider`; fuso de negócio e igualdade na expiração ainda pendentes (#91). UTC não define o calendário de negócio. |
| 8 | NUnit, NSubstitute e MTP | [Testes](testes.md), versões exatas em `Directory.Packages.props`; adoção de Bogus pendente (#89). |
| 9 | Coleções retornam 200, inclusive vazias | O adaptador legado ainda retorna 204 para lista vazia; migração coordenada pendente (#86). |
| 10 | Readiness e degradação explícita | Endpoints live/ready existentes; PostgreSQL crítico. CD-DEV usa gate pré-tráfego; o gate do CD-PROD versionado aguarda a primeira execução (#85). |
| 11 | Manutenção das ADRs | Buscar antes de decidir, usar MCP, linkar relacionadas, atualizar índice, conferir status no corpo e executar `run_doctor` após alterações. |
| 12 | Changelog humano | `CHANGELOG.md` existente; mudanças observáveis entram no PR. Workflow `Changelog` falha se o PR não alterar o arquivo, com opt-out pelo label `skip-changelog`. |
| 13 | SemVer pelo changelog | Processo adotado, com seção publicada `0.1.0`; não inferir incremento por mensagens de commit. |
| 14 | Tag anotada como fonte da versão | CD-PROD dispara pela tag anotada `vX.Y.Z` em `main` e injeta `X.Y.Z+<sha curto>`; nenhum arquivo de projeto guarda a versão. |
| 15 | Git Flow simplificado | Feature de `develop`, hotfix de `main`; sem branches `release/*` por padrão. |
| 16 | Estratégias de merge | Feature por squash; release, hotfix e back-merge por merge commit. Rulesets por branch (`main` só merge commit; `develop` squash/merge), rebase desabilitado, check `Branch policy` para origem e método, `Merge guard` pós-merge e `Back-merge` automático após CD-PROD; ver [fluxo Git](fluxo-git.md). |
| 17, 23 | Release e build único | CD-PROD versionado publica imagens e GitHub Release pela tag e promove a imagem por digest; primeira execução pendente. Disparo por push em `main` da ADR 23 ainda não implementado (#85). |
| 18, 24 | Pré-releases descartáveis de develop | CD-DEV publica imagens identificadas pelo commit e implanta no Cloud Run. Retenção de sete dias no registry confirmada pelo mantenedor. |
| 19 | Versão do build em runtime | `version` em `/health/live` e log na subida, lidos do `AssemblyInformationalVersionAttribute`; smoke tests conferem a versão implantada. Sem telemetria no projeto. |
| 20 | Inputs exatos e imutáveis | Pacotes com versões explícitas, bases Docker/Compose e Postgres do CI por digest, actions por SHA, runners versionados e SDK exato no CI; `global.json`, lockfiles e automação de atualização pendentes (#94). |

## Decisões específicas do projeto

- **Identidade própria e provisioning just-in-time:** `app_user.id` desacopla o domínio do Firebase. O frontend autentica pelo SDK; a API valida JWT e provisiona o usuário, sem receber senha nem usar Admin SDK.
- **Molde e lançamento separados:** snapshots preservam os valores históricos. Congelamento depende de pagamento/recebimento, não de uma tabela de auditoria. Regras completas em [domínio](dominio.md).
- **A-receber no lançamento:** pagamento e reembolso são estados independentes. Marcação em lote atua nos lançamentos; não há entidade separada de dívida ou settlement.
- **Projeção anual idempotente:** a aplicação identifica meses faltantes e a unicidade por molde/período impede duplicação. Uma corrida concorrente pode retornar conflito; não há garantia de implementação por `ON CONFLICT DO NOTHING`.
- **Split numérico e soft delete:** a fração representa a parte do owner; moldes inativos continuam disponíveis para histórico.
- **Isolamento na aplicação:** filtros por owner, não RLS. Ao consultar moldes inativos ignorando filtros, o repositório deve reaplicar explicitamente o owner.
- **Cloud Run e Neon:** desenvolvimento já usa Cloud Run; o CD de produção versionado passa a valer após integração em `main` e primeira execução. Conexões Neon requerem SSL; o PostgreSQL local de testes tem configuração própria.
- **HSTS na API, redirecionamento na borda:** fora de Development a API envia HSTS com `max-age` de 1 ano e `includeSubDomains`, sem `preload`. A API não redireciona HTTP.
- **Rotas sob `/api/v1`:** cutover sem aliases das rotas antigas; consumidores precisam usar o prefixo versionado. Contratos atuais em [API](api.md).
- **Schema físico derivado, não duplicado:** migrations são a origem versionada. O SQL gerado para a revisão/intervalo pertinente é a referência física; gere sob demanda conforme [schema](schema.md), sem manter um DDL manual ou anexar o artefato por rotina.

## Pendências (código × ADR)

Atualize o estado de cada item quando houver evidência de implementação; issue aberta pode conter trabalho parcialmente concluído. Ao resolver uma pendência, atualize a linha, o índice e as referências afetadas.

| Issue | ADR | Divergência atual |
|---|---|---|
| #86 | 9 | Coleção vazia retorna 204 em `ResultExtensions`; deveria retornar `200 []`. Mudança exige coordenação com o frontend. |
| #87 | 6 | `Program.cs` aplica migrations no startup em Development. |
| #83 | 6 | O CD-PROD versionado usa a imagem de migrations com bundle; a integração à release aguarda a primeira execução (#85). |
| #97 | 6 | O Compose local que simula Production executa o bundle antes da API; o fluxo de deploy Docker/Compose ainda precisa ser definido e integrado. |
| #88 | 1 | Faltam testes de arquitetura no CI; `SharedBillsEndpoint` define owner e deriva ano/mês no endpoint. |
| #89 | 8 | Bogus ainda não está instalado. |
| #90 | 3 | Alinhar `type`, `instance` e códigos ao contrato da ADR; atualmente `instance` representa a rota, não a ocorrência. |
| #91 | 7 | Datas/períodos derivados em UTC sem fuso de negócio; expiração usa `<=` em `PersonAccessLinksService` e `<` em `SharedPagesTokenService`. |
| #85 | 17, 23, 10 | CD-PROD versionado publica imagens e GitHub Release e prevê gate pré-tráfego, mas aguarda validação real. O disparo automático por push em `main` da ADR 23 permanece pendente. |
| #94 | 20 | Faltam SDK exato em `global.json`, lockfiles/restore travado e atualização automatizada. Workflows já fixam actions por SHA, runners, SDK do CI e imagens por digest. |

### Divergências adicionais a triar

Achados da revisão documental, **sem issue vinculada nesta revisão**. Não são autorização para alterar comportamento nem para enfraquecer as ADRs.

| Tema | Evidência e encaminhamento |
|---|---|
| Readiness (ADR 3) | `HealthEndpoints` devolve relatório JSON no 503, não ProblemDetails. Resolver o contrato sem declarar isso uma exceção normativa. |
| Diagnóstico em Development (ADR 3) | `Program.cs` habilita a página de exceção pelo ambiente, sem o opt-in restrito exigido pela ADR. A regra continua sendo resposta segura por padrão. |
| Garantias de domínio e persistência | Precisão, checks e FKs antes prometidos pelo DDL manual não correspondem integralmente às migrations; congelamento é protegido nos serviços/cálculos, não em todos os métodos das entidades. Avaliar garantias faltantes sem tratar resumo documental como prova de enforcement. |
| Back-merge automático (ADR 16) | Depende do GitHub App (`BACKMERGE_APP_CLIENT_ID`/`BACKMERGE_APP_PRIVATE_KEY`) e só passa a disparar quando o workflow estiver em `main`, a branch padrão. Até lá, back-merge manual pela [skill release](../.claude/skills/release/SKILL.md). Proteções de tags e do environment `production` já estão configuradas ([fluxo Git](fluxo-git.md)). |

## Release e manutenção

As regras são as ADRs; a execução autorizada fica na [skill release](../.claude/skills/release/SKILL.md), e a auditoria na [pre-commit-check](../.claude/skills/pre-commit-check/SKILL.md). Não duplique os comandos neste índice.

As pipelines ainda não implementam integralmente a ADR 23 (#85). `Changed` sem quebra não tem incremento explícito na tabela da ADR 13: confirmar a classificação com o responsável, sem assumir MINOR automaticamente.
