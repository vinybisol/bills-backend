# CLAUDE.md — Backend (Orçamento Pessoal)

Instruções para trabalhar neste repositório. Stack: .NET, Minimal APIs, EF Core, PostgreSQL (Neon) e JWT do Firebase; hospedagem no Azure Web App.

## Fontes de verdade

- As **ADRs** no MCP `adrs` governam as decisões. Consulte as pertinentes antes de decidir; para criar ou alterar uma ADR, siga a ADR 11. Não mantenha contagens de ADRs neste arquivo.
- [Decisões e pendências](docs/decisoes.md) relaciona as ADRs ao código. Código novo segue a regra; divergência existente não é precedente nem autorização para correção fora do escopo.
- [Arquitetura](docs/arquitetura.md), [domínio](docs/dominio.md), [API](docs/api.md) e [testes](docs/testes.md) concentram os detalhes. [README](README.md) contém configuração e execução local.
- Para o schema físico, use o **SQL gerado das migrations versionadas**, na revisão e no intervalo pertinentes. Gere somente quando necessário; não mantenha DDL manual nem anexe o artefato por rotina. Procedimento em [schema](docs/schema.md).
- Versões exatas de pacotes ficam em `Directory.Packages.props`, não em cópias na documentação. Mantenha NUnit na versão estável mais recente compatível, explicitamente fixada e validada; nunca use `latest`, curingas ou ranges (ADRs 8 e 20).

## Escopo e autonomia

- Respeite o pedido: análise e planejamento não autorizam alterações. Não descarte mudanças locais alheias.
- Agentes especializados e skills são opcionais conforme a tarefa e a disponibilidade; não há agente C# obrigatório. Use somente orientações compatíveis com as ADRs e o stack do repositório.
- Commit, push, PR, merge, tag e deploy exigem solicitação ou autorização explícita. Após a entrega, pare; não inicie outra issue automaticamente.
- Nunca versione segredos, dados reais, configurações locais, outputs de build ou relatórios temporários. Não exponha credenciais em logs.

## Regras essenciais de implementação

- **Camadas (ADR 1):** `Api → Application → Domain`; `Data → Application/Domain`. `Application` não conhece EF; `Domain` não depende das outras camadas. Na API, só `Program.cs` conhece `Data` para composição de DI.
- Siga `CategoryEndpoints`/`CategoryService`/`CategoryRepository`, criando apenas os elementos necessários. Serviços e repositórios concretos são `internal sealed`; contratos ficam em `Application/Abstractions`; registre em `RegisterApplications`/`RegisterData`.
- Endpoints finos recebem request, serviço e `CancellationToken`; não acessam `AppDbContext` nem claims do Firebase. Use `UserEndpointFilter`, exceto em endpoints intencionalmente anônimos.
- **Falhas (ADRs 2 e 3):** esperadas retornam `Result`/`Error` estável; exceções são para o inesperado. Traduza somente falhas de infraestrutura com significado conhecido. O adaptador HTTP produz ProblemDetails; veja o contrato e as divergências atuais em `docs/api.md`.
- **Coleções (ADR 9):** endpoint novo retorna `200` com array, inclusive `[]`. Não replique o `204` legado para lista vazia; a migração dos existentes é coordenada pela #86.
- **Persistência (ADR 5):** repositórios não comitam nem expõem tipos EF; o serviço chama `IUnitOfWork.SaveChangesAsync` uma vez por caso de uso de escrita.
- **Tempo (ADR 7):** injete `TimeProvider` na Application, capture um instante por operação e passe valores explícitos ao Domain. Instantes em UTC; datas de negócio como datas, no fuso explicitamente definido. Não leia o relógio diretamente nem escolha um fuso implícito; a definição pendente está na #91.
- **Configuração (ADR 4):** `IOptions<T>` validado com `ValidateOnStart()`, sem fallback silencioso. Valores por ambiente vêm de configuração externa; chave obrigatória nova entra nos exemplos de Development/Production e na tabela do README.
- **Migrations (ADR 6):** não altere migrations já aplicadas. Execução explícita no CD; localmente, siga o README e confira o banco-alvo. Nunca migre em startup ou health. Mudanças devem ser compatíveis com a versão anterior; falha interrompe o deploy, sem rollback automático.
- **Readiness (ADR 10):** liveness não depende de serviços externos; PostgreSQL é crítico para readiness. Checks leves, limitados por timeout e sem efeitos colaterais. Classifique dependências novas e documente degradação.
- **Build (ADRs 14, 19 e 20):** versão da aplicação vem do build/tag, nunca de constantes ou propriedades de versão editadas no projeto. Inputs fixados por versão exata, SHA ou digest; lockfiles e restore travado conforme ADR 20.

## Invariantes de domínio

- `owner_id` identifica o `app_user.id` interno, nunca o uid do Firebase. Preserve isolamento por owner em toda consulta, inclusive ao ignorar filtros para acessar moldes inativos. `firebase_uid` fica restrito à identidade; provisioning é just-in-time.
- Lançamentos guardam snapshots de valores e split; editar molde não reescreve histórico. Despesa paga e receita recebida ficam congeladas; editar deve retornar 409. Somente unpay/unreceive descongela.
- Recálculo alcança lançamentos não pagos do período informado em diante, inclusive anos seguintes; não altera pagos.
- A-receber pertence ao `bill_entry`. `paid` (eu paguei) e `received` (a pessoa me reembolsou) são independentes.
- `split_ratio` é minha fração: 1 = integralmente minha, 0 = repasse. Menor que 1 exige pessoa; igual a 1 proíbe pessoa.
- Moldes usam soft delete (`active=false`), nunca exclusão física. Detalhes e localização das garantias atuais em `docs/dominio.md`.

## Testes

- Siga a ADR 8: NUnit, NSubstitute e MTP. Mudança de lógica exige testes unitários; mudança em endpoints exige integração, incluindo autenticação e banco.
- Dados decisivos e datas de referência são explícitos; dados incidentais via Bogus com seed local conforme a ADR. Use factories de entidades e os helpers existentes.
- Durante a implementação, rode apenas os projetos/fixtures pertinentes com `dotnet test --project <caminho> --filter ...`. Não rode a solução inteira a cada edição.
- Integração: banco exclusivo de testes, uid distinto por teste, Respawn uma vez por fixture e assembly sem paralelismo. Não resete o banco por teste.
- Antes de abrir PR com código, rode a suíte completa uma vez; não abra com falhas. Revisões exclusivamente documentais verificam referências e exemplos, sem exigir banco. Comandos e troubleshooting em `docs/testes.md`.

## Git, changelog e release

- ADRs 15 e 16: feature parte de `develop` atualizado e entra nele por squash; hotfix parte de `main` e entra por merge commit. Entre `develop` e `main`, sempre merge commit, sem squash, rebase ou cherry-pick.
- Trabalhe em branch curta; não faça push direto nas permanentes. PR de feature tem título descritivo no imperativo e `Closes #n` quando aplicável. Aguarde aprovação humana; bypass não é autorização implícita.
- Commits **sem** trailer `Co-authored-by:`, inclusive squash e merge.
- ADR 12: mudança observável pelo consumidor adiciona entrada em `[Unreleased]` no mesmo PR. Documentação interna, testes e refactor sem mudança de comportamento não alteram o changelog.
- ADRs 13, 14 e 17–19: versão escolhida pelo changelog, tag anotada imutável em `main`, release por tag e artefato único; depois, back-merge em `develop`. Estado atual da automação em `docs/decisoes.md`.
- Antes de commit/PR, use a skill [pre-commit-check](.claude/skills/pre-commit-check/SKILL.md); só commite com veredito `PRONTO PARA COMMIT`. Para executar release/hotfix/back-merge autorizado, siga [release](.claude/skills/release/SKILL.md), sem duplicar o procedimento aqui.
