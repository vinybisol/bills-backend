---
name: pre-commit-check
description: Audita mudanças locais e commits da branch antes de commit, PR, release ou hotfix, conforme as ADRs e regras do repositório. Somente leitura; informa PRONTO PARA COMMIT ou BLOQUEADO, sem corrigir, commitar ou publicar automaticamente.
---

# Checagem pré-commit

Esta skill **somente analisa**. Não edite arquivos, faça fetch, troque de branch, commite, publique ou crie tags durante a auditoria. Correções e atualização de refs precisam de autorização separada; depois delas, reavalie o diff afetado.

Fontes: ADRs pertinentes via MCP `adrs`, `CLAUDE.md` e `docs/decisoes.md`. Não reprove por dívida preexistente fora do escopo, mas reprove novas divergências ou cópias de padrões legados. Não aprove com evidências ausentes.

## 1. Definir o que está sendo revisado

```powershell
git --no-pager status -sb
git branch --show-current
git --no-pager diff --stat
git --no-pager diff --cached --stat
git ls-files --others --exclude-standard
```

| Trabalho | Base | Destino e merge |
|---|---|---|
| `feature/<nome>` | `origin/develop` | `develop`, squash |
| `hotfix/<nome>` | `origin/main` | `main`, merge commit |
| Release | `origin/main` | `develop` → `main`, merge commit |
| Back-merge | `origin/develop` | `main` → `develop`, merge commit |

Confirme refs e SHA analisados. Consulte o GitHub se necessário, sem alterar o remoto. Se refs estiverem ausentes ou desatualizadas para concluir a revisão, informe a limitação e solicite sua atualização.

Para feature/hotfix, use a base correspondente:

```powershell
$base = 'origin/develop' # hotfix: origin/main
git merge-base $base HEAD
git --no-pager log --oneline "${base}..HEAD"
git --no-pager diff "${base}...HEAD"
git --no-pager diff
git --no-pager diff --cached
```

**Leia todos os diffs**, não apenas nomes, estatísticas ou mensagens de commit. Arquivos não rastreados também entram na revisão. Worktree limpo não significa branch sem mudanças.

Para release/back-merge, examine os commits exclusivos dos dois lados e o diff entre origem e destino. Em release, o escopo inclui o código que será liberado, não apenas o commit do changelog.

## 2. Branch e histórico (ADRs 15 e 16)

- [ ] Base e destino corretos; nome curto em kebab-case. Estar atrás da ponta da base não prova origem incorreta: examine merge-base e histórico antes de pedir sincronização.
- [ ] Origem aceita pelo check obrigatório `Branch policy`: `main` ← `develop`/`hotfix/*`; `develop` ← `feature/*`/`main`.
- [ ] Mudança coerente e dentro do pedido. Nenhum commit/push direto em branch protegida, inclusive preparação de release: use PR.
- [ ] Sem cherry-pick entre permanentes nem squash/rebase entre `main` e `develop`.
- [ ] Sem alteração silenciosa de histórico ou recuperação por estratégia que descarte conteúdo.
- [ ] Sem trailer `Co-authored-by:` nos commits do escopo; conferir também a mensagem proposta de squash/merge.
- [ ] Título do PR descritivo no imperativo; `Closes #n` no corpo quando aplicável.
- [ ] Check obrigatório `Changelog updated`: o PR altera `CHANGELOG.md` ou terá o label `skip-changelog`. O label só vale quando o consumidor não observa nenhum efeito (testes, refactor, pipeline, documentação interna, back-merge sem diff no changelog); nunca para esconder mudança observável. Indique no relatório qual dos dois se aplica.

## 3. Changelog e versão (ADRs 12–14, 18 e 19)

- [ ] Mudança observável pelo consumidor está em `[Unreleased]` no mesmo PR, na categoria correta: `Added`, `Changed`, `Deprecated`, `Removed`, `Fixed` ou `Security`.
- [ ] Texto descreve efeito no produto; quebra de contrato e coordenação com o frontend são explícitas.
- [ ] Documentação interna, testes, refactor sem mudança de comportamento, build e atualização rotineira de dependência não alteram o changelog.
- [ ] Seções publicadas são preservadas. Exceções de preparação: release move `[Unreleased]` para a nova seção; hotfix cria seção própria sem consumir entradas pendentes de develop.
- [ ] Versão da aplicação não foi hardcoded em código, configuração ou propriedades de projeto. `PackageVersion` de dependências não é versão da aplicação.
- [ ] Quando o diff altera o build: tag fornece versão de release; pré-release vem da última tag alcançável, run e SHA; histórico/tags estão disponíveis. Pré-release retida por sete dias e nunca promovida.
- [ ] Versão em runtime vem de `AssemblyInformationalVersionAttribute`; ausência de versão injetada usa placeholder, não falha.

Escolha de incremento segue a ADR 13: quebra → MAJOR (MINOR aceitável em `0.y.z`); `Added`/`Deprecated` → MINOR; apenas `Fixed`/`Security` → PATCH. Se `Changed` sem quebra deixar a escolha indeterminada, solicite decisão; não invente regra. `[Unreleased]` vazio não autoriza release sem mudança.

## 4. Pinning (ADR 20)

- [ ] Pacotes com versões exatas no CPM, sem `Version=` em `PackageReference`, ranges ou curingas.
- [ ] `RestorePackagesWithLockFile`, lockfiles versionados e restore `--locked-mode` no CI conforme ADR 20. Não tratar lockfile como opcional; ausência preexistente pertence à #94, sem dispensar inputs novos da regra.
- [ ] SDK exato em `global.json`, `rollForward: disable` e CI consumindo o mesmo arquivo quando esses inputs forem alterados.
- [ ] Actions por SHA completo com versão legível; runners versionados, sem labels flutuantes.
- [ ] Imagens em Dockerfile, Compose e workflows por tag + digest.
- [ ] Atualizações de versões são deliberadas e verificadas, não `latest`. NUnit acompanha a estável mais recente compatível, fixada no manifesto.

## 5. Código e arquitetura (ADRs 1–10)

Confira o que o diff toca, seguindo `docs/arquitetura.md`, `docs/dominio.md` e `docs/api.md`:

- [ ] Dependências para dentro, endpoint fino e isolamento por owner; exceção anônima intencional.
- [ ] Falha esperada via Result, erro HTTP em ProblemDetails e endpoint novo com coleção vazia → `200 []`.
- [ ] Serviço controla o commit; repositório não expõe EF nem salva isoladamente.
- [ ] Tempo injetado, um instante por operação, fuso de negócio explícito e borda de expiração definida.
- [ ] Configuração validada na subida e documentada nos exemplos/README.
- [ ] Dependência externa classificada; readiness leve, limitado e sem efeitos colaterais.
- [ ] Migrations aplicadas não foram editadas; mudanças novas compatíveis com a versão anterior.
- [ ] Snapshots, congelamento, split, soft delete e identidade interna preservados.

## 6. Evidência de validação

- [ ] Lógica nova/alterada com unitários; endpoint novo/alterado com integração, incluindo autenticação e banco.
- [ ] Integração respeita uid por teste, Respawn por fixture e ausência de paralelismo.
- [ ] Dados decisivos explícitos, tempo fixo e factories/helpers existentes.
- [ ] Subconjunto pertinente executado com `--project`; antes de PR com código, suíte completa verde para o estado revisado.
- [ ] Mudança exclusivamente documental: referências, caminhos e exemplos conferidos. Não exigir PostgreSQL sem mudança de comportamento; CI do PR continua obrigatório.

Comandos em `docs/testes.md`. Registre execução e resultado, sem repetir uma suíte já válida para o mesmo estado. Se validação necessária estiver bloqueada ou falhando, não aprove; não substitua integração por sucesso de unitários.

## 7. Arquivos e documentação

- [ ] Sem segredos, dados reais, configurações locais, `bin/`, `obj/` ou resultados de testes no diff.
- [ ] Documentação afetada atualizada e sem duplicação de regras ou versões voláteis.
- [ ] Schema descrito a partir das migrations; se necessário, SQL gerado sob demanda, sem DDL manual nem anexação por rotina.
- [ ] Pendência resolvida tem estado atualizado em `docs/decisoes.md`, sem presumir conclusão de uma issue parcialmente implementada.

## 8. Fluxos especiais

Para **executar** release/hotfix/back-merge, use a skill `release` com autorização específica. Aqui apenas confira:

- Preparação da release por PR em develop; release em main por merge commit.
- Tag anotada inédita e associada ao commit liberado; tags publicadas não são reescritas.
- Pipeline e verificações correspondem ao SHA/tag liberado, não simplesmente ao último run.
- Back-merge por merge commit preserva a ancestralidade da tag.
- Hotfix mantém as entradas pendentes de develop ao reconciliar o changelog.

## 9. Relatório

Informe SHA/base, escopo (branch e mudanças locais), principais achados e evidências.

| Área | Status | Evidência ou bloqueio |
|---|---|---|
| Branch e histórico | Conforme / Bloqueado / Não aplicável | |
| Changelog e versão | | |
| Pinning | | |
| Código e testes | | |
| Arquivos e documentação | | |

**Veredito:** `PRONTO PARA COMMIT` ou `BLOQUEADO`, com motivos. Sugira título do PR quando pertinente. O veredito **não autoriza** edição, commit, push, merge ou deploy.
