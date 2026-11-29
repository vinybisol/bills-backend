---
name: release
description: Executa uma release (develop → main) ou um hotfix (hotfix/* → main) de ponta a ponta seguindo as ADRs 12–17: escolhe a versão pelo changelog, faz o commit de release via PR, merge commit em main, tag anotada vX.Y.Z, back-merge em develop e verifica o deploy de produção. Use quando pedirem "liberar a release", "fazer release", "atualizar a main", "publicar versão" ou "fazer hotfix".
---

# Release

Objetivo: liberar uma versão sem quebrar o histórico nem a produção. Esta skill **executa** (cria branch, PR, merge, tag), mas **para e confirma com o usuário** antes de toda ação irreversível: merge em `main` (dispara deploy de produção) e push de tag (imutável).

Fonte das regras: ADRs 12–17 (MCP `adrs`) e `CLAUDE.md` › "Git flow" e "Changelog, versão e release". Antes de commitar o que esta skill altera, valide com a skill `pre-commit-check`.

## Fatos do repositório (conferir se mudaram)

- `develop` e `main` são protegidas (ruleset "Protected"): toda mudança entra por **PR** com 1 aprovação e o check **`CI result`** verde. Só o dono do repositório tem bypass.
- `develop` aceita squash (feature) e merge commit; `main` ↔ `develop` **sempre merge commit**, nunca squash/rebase (ADR 16).
- Push em `main` dispara `cd-prod.yml` (**deploy de produção**). Push em `develop` dispara `cd-dev.yml`.
- Configuração por ambiente é obrigatória (ADR 4, README › "Configuração por ambiente"): faltando variável no App Service, a API **não sobe**.
- App Service F1: logo após o deploy há cold start; health pode responder 404/503 por alguns segundos.
- **GitHub Release**: é publicada pela pipeline de release (ADR 17, pendência #85). **Não crie GitHub Release manualmente** enquanto a #85 estiver aberta; quando ela for fechada, a pipeline passa a publicar pela tag.

## Como fazer os merges

No início, pergunte ao usuário (ferramenta de pergunta, não texto solto) como mergear os PRs desta execução:

- **`--admin`**: o agente faz `gh pr merge <n> --admin` **só depois** do `CI result` verde.
- **Usuário aprova**: o agente abre o PR, avisa e **espera** o usuário aprovar/mergear antes de seguir.

Esperar o CI corretamente — **nunca** encadeie `--watch` com `Select -First`/`head` (corta a espera e o merge sai com CI pendente):

```powershell
Start-Sleep 20   # dá tempo do workflow registrar os checks
gh pr checks <n> --watch --interval 20 | Out-Null
gh pr checks <n> | Select-String 'CI result|fail|pending'   # exige "CI result pass" e nenhum fail/pending
gh pr view <n> --json mergeable,mergeStateStatus            # MERGEABLE; BLOCKED só por falta de aprovação
```

## 1. Pré-checagens (release)

```powershell
git fetch --all --prune --tags
git switch develop; git pull --ff-only
git status -sb                                             # árvore limpa
git --no-pager log --oneline origin/main..origin/develop   # o que vai na release
git --no-pager log --oneline origin/develop..origin/main   # deve ser vazio (ver "Divergência")
git tag -l; git ls-remote --tags origin                    # tags existentes
gh pr list --base develop --state open                     # PRs que deveriam entrar antes?
```

- [ ] `## [Unreleased]` do `CHANGELOG.md` **não** está vazio. Vazio = nada a liberar; **pare**.
- [ ] Revise as entradas (efeito para o consumidor, categorias certas, duplicadas juntas, `Changed` que quebra contrato explícito).
- [ ] Pergunte se há PRs abertos que precisam entrar antes.
- [ ] Confirme com o usuário que **todas as variáveis obrigatórias** (tabela do README, incluindo chaves novas desta release) estão no App Service de **produção**. Sem confirmação, **não** faça merge em `main`.

### Divergência `develop` × `main`

Se `origin/develop..origin/main` não for vazio (ex.: um squash antigo em `main`), o PR `develop` → `main` terá conflito. Verifique se o conteúdo de `main` já existe em `develop`:

```powershell
$mainTree = git rev-parse 'origin/main^{tree}'
git rev-list origin/develop | ? { (git rev-parse "$_^{tree}") -eq $mainTree } | Select -First 1
```

- **Achou um commit** (árvore de `main` idêntica a um commit de `develop`): `main` não tem nada novo. Crie `feature/sincronizar-main-em-develop` a partir de `origin/develop`, rode `git merge -s ours origin/main`, confirme que `git diff origin/develop HEAD` é **vazio**, abra PR para `develop` e mergeie com **merge commit** (nunca squash — perderia a ancestralidade).
- **Não achou**: `main` tem mudança que `develop` não tem. **Pare** e mostre o diff ao usuário; resolver exige back-merge real com resolução de conflito, decidido por ele.

## 2. Versão (ADRs 13 e 14)

Sugira pelo `[Unreleased]` (o maior incremento vence) e **confirme com o usuário**:

| Categorias presentes | Incremento |
|---|---|
| `Removed` ou `Changed` que quebra contrato | MAJOR (MINOR enquanto `0.y.z`) |
| `Added`, `Deprecated`, ou `Changed` sem quebra | MINOR |
| Só `Fixed`/`Security` | PATCH |

Sem tag anterior: primeira versão (normalmente `0.1.0`). A tag escolhida **não pode existir** (local nem remota) — tag publicada é imutável; erro → nova versão.

## 3. Commit de release (via PR em `develop`)

```powershell
git switch -c feature/release-vX.Y.Z origin/develop
```

No `CHANGELOG.md`:

1. Renomeie `## [Unreleased]` para `## [X.Y.Z] - AAAA-MM-DD` (data de hoje) e crie um `## [Unreleased]` vazio acima.
2. Atualize os links no fim do arquivo:
   ```
   [Unreleased]: https://github.com/vinybisol/bills-backend/compare/vX.Y.Z...HEAD
   [X.Y.Z]: https://github.com/vinybisol/bills-backend/compare/vANTERIOR...vX.Y.Z
   ```
   Primeira versão: `[X.Y.Z]: https://github.com/vinybisol/bills-backend/releases/tag/vX.Y.Z`.

Commit `Preparar release vX.Y.Z` (**sem** trailer `Co-authored-by:` — vale para todo commit desta skill), push, PR para `develop` com o mesmo título → CI verde → merge **squash** (é uma feature).

## 4. `develop` → `main` (merge commit)

```powershell
gh pr create --base main --head develop --title "Release vX.Y.Z" --body "Release vX.Y.Z (merge commit, ADR 16). Notas: seção [X.Y.Z] do CHANGELOG."
```

- [ ] `mergeable` = `MERGEABLE` (senão volte a "Divergência").
- [ ] CI verde.
- [ ] **Confirme com o usuário** imediatamente antes: "o merge em `main` dispara o deploy de produção".
- Merge com **`--merge`** (merge commit), **sem** `--delete-branch` (é a `develop`!).

## 5. Tag anotada

```powershell
git fetch origin; git switch main; git pull --ff-only
git ls-remote --tags origin vX.Y.Z      # deve ser vazio
git tag -a vX.Y.Z -m "vX.Y.Z"
git push origin vX.Y.Z                   # push de branch não envia tag
```

A tag vai no commit de merge em `main`. Confirme com o usuário antes do push (imutável).

## 6. Back-merge `main` → `develop` (merge commit)

```powershell
gh pr create --base develop --head main --title "Back-merge main em develop (vX.Y.Z)" --body "Back-merge pós-release vX.Y.Z (ADR 16), merge commit."
```

CI verde → merge com **`--merge`**, **sem** `--delete-branch` (é a `main`!). Depois:

```powershell
git fetch origin
git merge-base --is-ancestor vX.Y.Z origin/develop    # exit 0 = tag alcançável a partir de develop
git --no-pager diff --stat origin/main origin/develop # deve ser vazio logo após o back-merge
```

## 7. Verificação de produção

```powershell
gh run list --workflow cd-prod.yml --limit 1 --json status,conclusion,headSha
```

- [ ] Run do commit de merge da release com `conclusion: success` (espere com `gh run watch <id>` se estiver em andamento).
- [ ] Health com retry (cold start do F1 — tente por ~2 min antes de declarar falha):
  ```powershell
  $app = gh variable list --env production --json name,value --jq '.[] | select(.name=="AZURE_WEBAPP_NAME") | .value'
  $base = "https://$app.azurewebsites.net"
  foreach ($p in 'live','ready') { $r = Invoke-WebRequest "$base/api/v1/health/$p" -SkipHttpErrorCheck -TimeoutSec 60; "$p $($r.StatusCode) $([string]$r.Content)" }
  ```
  `live` = 200; `ready` = 200 com `postgres` e `migrations` `healthy`.
- [ ] CORS da origem de produção (preflight):
  ```powershell
  (Invoke-WebRequest "$base/api/v1/health/live" -Method Options -Headers @{ Origin = 'https://bills-261c7.web.app'; 'Access-Control-Request-Method' = 'GET' }).Headers['Access-Control-Allow-Origin']
  ```
- Falhou → **pare**, mostre o log (`gh run view <id> --log-failed`) e as variáveis suspeitas. Sem rollback automático; tag publicada não é apagada (correção = nova versão PATCH ou hotfix).

## 8. Limpeza

```powershell
git switch develop; git pull --ff-only
git fetch --prune
```

Apague só as branches locais **desta** execução (`feature/release-vX.Y.Z`, `feature/sincronizar-main-em-develop`). Nunca apague `main`/`develop`.

## Hotfix (`hotfix/<nome>` → `main`)

Para correção urgente do que está em produção (ADRs 15 e 16):

1. `git switch -c hotfix/<nome> origin/main`. Só a correção, com testes (valide com `pre-commit-check`).
2. Versão **PATCH** da última tag. No `CHANGELOG.md`, crie `## [X.Y.Z] - AAAA-MM-DD` **logo abaixo** de `## [Unreleased]` (não mexa nas entradas pendentes de `[Unreleased]`), com `### Fixed`/`### Security`, e atualize os links (`[Unreleased]` passa a comparar a partir de `vX.Y.Z`).
3. PR `hotfix/<nome>` → `main`, CI verde, **confirmar** (deploy de produção) → merge **commit** (`--merge`).
4. Tag anotada no `main` (passo 5).
5. Back-merge `main` → `develop` (passo 6). Conflito no `CHANGELOG.md`: mantenha as entradas de `[Unreleased]` de `develop` **e** a nova seção `[X.Y.Z]`.
6. Verificação de produção (passo 7) e limpeza.

## Relatório

| Etapa | Status | Observação |
|---|---|---|
| Pré-checagens | ✅ / ❌ | changelog, divergência, variáveis de prod |
| Versão | ... | `vX.Y.Z` + motivo do incremento |
| Commit de release | ... | PR #n |
| `develop` → `main` | ... | PR #n, merge commit |
| Tag | ... | `vX.Y.Z` → sha |
| Back-merge | ... | PR #n; tag alcançável a partir de `develop` |
| Produção | ... | cd-prod, `live`, `ready`, CORS |

Mencione que a GitHub Release ainda é responsabilidade da pipeline (#85) enquanto ela não existir.
