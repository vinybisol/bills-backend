# Decisões de arquitetura (por quê)

As decisões gerais vivem no repositório de **ADRs**, acessível pelo MCP `adrs`. Este índice explica sua aplicação local; não substitui o texto das ADRs. Código novo segue as regras. Divergências abaixo são pendências, não exceções aceitas.

## Índice das ADRs

| ADR | Decisão | Aplicação e estado atual |
|---|---|---|
| 1 | Clean Architecture | Quatro camadas; [arquitetura](arquitetura.md). Testes de dependências e orquestração de `SharedBillsEndpoint` pendentes (#88). |
| 2 | Result para falhas esperadas | `Domain/Abstractions/Result.cs` e serviços de Application. Tratamento de tokens inválidos ainda requer revisão; ver triagem abaixo. |
| 3 | Erros em RFC 9457 ProblemDetails | [Contrato HTTP](api.md). Alinhamento de `type`/`instance`/`code` pendente (#90); readiness e diagnóstico Development também precisam de triagem. |
| 4 | Configuração validada no startup | `IOptions<T>` validado na subida. Chaves e modelos por ambiente no [README](../README.md). |
| 5 | Repositórios e Unit of Work | Contratos em Application, implementação EF em Data; serviço controla o commit. |
| 6 | Migrations no CD | Migrations versionadas em Data; execução local manual. Remoção do startup (#87), bundle (#83) e fluxo Docker (#97) pendentes. |
| 7 | Relógio injetável e fuso explícito | `TimeProvider` e `FixedTimeProvider`; fuso de negócio e igualdade na expiração ainda pendentes (#91). UTC não define o calendário de negócio. |
| 8 | NUnit, NSubstitute e MTP | [Testes](testes.md), versões exatas em `Directory.Packages.props`; adoção de Bogus pendente (#89). |
| 9 | Coleções retornam 200, inclusive vazias | O adaptador legado ainda retorna 204 para lista vazia; migração coordenada pendente (#86). |
| 10 | Readiness e degradação explícita | Endpoints live/ready existentes; PostgreSQL crítico. Gate antes de tráfego pendente (#85). |
| 11 | Manutenção das ADRs | Buscar antes de decidir, usar MCP, linkar relacionadas, atualizar índice, conferir status no corpo e executar `run_doctor` após alterações. |
| 12 | Changelog humano | `CHANGELOG.md` existente; mudanças observáveis entram no PR. Check automatizado pendente (#82). |
| 13 | SemVer pelo changelog | Processo adotado, com seção publicada `0.1.0`; não inferir incremento por mensagens de commit. |
| 14 | Tag anotada como fonte da versão | Tag anotada `v0.1.0` publicada; injeção da versão nas pipelines ainda pendente (#82). |
| 15 | Git Flow simplificado | Feature de `develop`, hotfix de `main`; sem branches `release/*` por padrão. |
| 16 | Estratégias de merge | Feature por squash; release, hotfix e back-merge por merge commit. |
| 17 | Release por tag, build único | CD de produção ainda dispara por push em `main` e recompila (#85). |
| 18 | Pré-releases descartáveis de develop | Cálculo de versão e artefatos com retenção de sete dias pendentes (#82). |
| 19 | Versão do build em runtime | Docker aceita versão no build; exposição no health/logs e injeção no CD pendentes (#82). |
| 20 | Inputs exatos e imutáveis | Pacotes com versões explícitas e bases Docker/Compose por digest; SDK, actions, runners, lockfiles e automação de atualização pendentes (#94). |

## Decisões específicas do projeto

- **Identidade própria e provisioning just-in-time:** `app_user.id` desacopla o domínio do Firebase. O frontend autentica pelo SDK; a API valida JWT e provisiona o usuário, sem receber senha nem usar Admin SDK.
- **Molde e lançamento separados:** snapshots preservam os valores históricos. Congelamento depende de pagamento/recebimento, não de uma tabela de auditoria. Regras completas em [domínio](dominio.md).
- **A-receber no lançamento:** pagamento e reembolso são estados independentes. Marcação em lote atua nos lançamentos; não há entidade separada de dívida ou settlement.
- **Projeção anual idempotente:** a aplicação identifica meses faltantes e a unicidade por molde/período impede duplicação. Uma corrida concorrente pode retornar conflito; não há garantia de implementação por `ON CONFLICT DO NOTHING`.
- **Split numérico e soft delete:** a fração representa a parte do owner; moldes inativos continuam disponíveis para histórico.
- **Isolamento na aplicação:** filtros por owner, não RLS. Ao consultar moldes inativos ignorando filtros, o repositório deve reaplicar explicitamente o owner.
- **Azure Web App F1 e Neon pooler:** operação sujeita a cold start; conexões Neon requerem SSL. O PostgreSQL local de testes tem configuração própria.
- **Rotas sob `/api/v1`:** cutover sem aliases das rotas antigas; consumidores precisam usar o prefixo versionado. Contratos atuais em [API](api.md).
- **Schema físico derivado, não duplicado:** migrations são a origem versionada. O SQL gerado para a revisão/intervalo pertinente é a referência física; gere sob demanda conforme [schema](schema.md), sem manter um DDL manual ou anexar o artefato por rotina.

## Pendências (código × ADR)

Atualize o estado de cada item quando houver evidência de implementação; issue aberta pode conter trabalho parcialmente concluído. Ao resolver uma pendência, atualize a linha, o índice e as referências afetadas.

| Issue | ADR | Divergência atual |
|---|---|---|
| #86 | 9 | Coleção vazia retorna 204 em `ResultExtensions`; deveria retornar `200 []`. Mudança exige coordenação com o frontend. |
| #87 | 6 | `Program.cs` aplica migrations no startup em Development. |
| #83 | 6 | CD executa `dotnet ef database update` do código-fonte, sem bundle único associado à release. |
| #97 | 6 | Definir execução de migrations no fluxo Docker/Compose; atualmente é manual. |
| #88 | 1 | Faltam testes de arquitetura no CI; `SharedBillsEndpoint` define owner e deriva ano/mês no endpoint. |
| #89 | 8 | Bogus ainda não está instalado. |
| #90 | 3 | Alinhar `type`, `instance` e códigos ao contrato da ADR; atualmente `instance` representa a rota, não a ocorrência. |
| #91 | 7 | Datas/períodos derivados em UTC sem fuso de negócio; expiração usa `<=` em `PersonAccessLinksService` e `<` em `SharedPagesTokenService`. |
| #82 | 12–14, 18–19 | Changelog e tag anotada já existem; faltam check de changelog, versão injetada nas pipelines, pré-releases e versão exposta em runtime. |
| #85 | 17, 10 | Produção publica por push em `main` com build próprio, sem gate pré-tráfego nem smoke test automatizado pós-deploy. Desenvolvimento tem smoke tests, mas somente depois do deploy. |
| #94 | 20 | Faltam SDK exato em `global.json`, actions por SHA, runners versionados, digest do Postgres no CI, lockfiles/restore travado e atualização automatizada. Bases Docker e Compose já estão fixadas por digest. |

### Divergências adicionais a triar

Achados da revisão documental, **sem issue vinculada nesta revisão**. Não são autorização para alterar comportamento nem para enfraquecer as ADRs.

| Tema | Evidência e encaminhamento |
|---|---|
| Banco-alvo do tooling (ADRs 4 e 6) | `AppDbContextFactory` sobrescreve a conexão em Debug para `bills_test`. O procedimento local usa Release e conexão explícita; remover o override exige mudança de código separada. |
| Readiness (ADR 3) | `HealthEndpoints` devolve relatório JSON no 503, não ProblemDetails. Resolver o contrato sem declarar isso uma exceção normativa. |
| Diagnóstico em Development (ADR 3) | `Program.cs` habilita a página de exceção pelo ambiente, sem o opt-in restrito exigido pela ADR. A regra continua sendo resposta segura por padrão. |
| Tokens inválidos (ADRs 2 e 3) | `SharedPagesTokenService` usa `Error.InvalidOperation` em falhas esperadas e pode lançar ao decodificar tokens; há caminhos que viram 500. Definir e testar os status/códigos apropriados. |
| Garantias de domínio e persistência | Precisão, checks e FKs antes prometidos pelo DDL manual não correspondem integralmente às migrations; congelamento é protegido nos serviços/cálculos, não em todos os métodos das entidades. Avaliar garantias faltantes sem tratar resumo documental como prova de enforcement. |

## Release e manutenção

As regras são as ADRs; a execução autorizada fica na [skill release](../.claude/skills/release/SKILL.md), e a auditoria na [pre-commit-check](../.claude/skills/pre-commit-check/SKILL.md). Não duplique os comandos neste índice.

As pipelines ainda não implementam integralmente o fluxo por tag. Não inferir release automatizada ou versão em runtime apenas da existência de `v0.1.0`. `Changed` sem quebra não tem incremento explícito na tabela da ADR 13: confirmar a classificação com o responsável, sem assumir MINOR automaticamente.
