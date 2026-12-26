---
name: release
description: Executa release, hotfix ou back-merge expressamente autorizado, com PRs, CI, merge commit entre branches permanentes, tag anotada e verificação do deploy correto. Confirma publicação e ações em produção; não faz recuperação automática de histórico.
---

# Release

Use somente quando o usuário pedir execução de release/hotfix/back-merge. Pedido de análise não autoriza executar esta skill.

Fontes: ADRs 6, 10 e 12–20, `CLAUDE.md` e `docs/decisoes.md`. Antes de cada commit desta execução, rode `pre-commit-check`; corrija bloqueios somente com autorização. Commits não levam trailer `Co-authored-by:`.

## 1. Confirmar escopo e estado atual

- Pergunte se é release ou hotfix e se há mudanças que ainda devem entrar. Back-merge isolado não cria nova release/tag.
- O padrão é abrir PR e aguardar aprovação humana. `--admin` só pode ser usado com autorização explícita de bypass para o PR correspondente, nunca para contornar CI falhando ou pendente.
- Confira no GitHub as regras vigentes das branches; não presuma bypass a partir da identidade do usuário.
- Confira `git status -sb` **antes** de trocar de branch; preserve alterações locais.
- Atualize refs/tags e confirme os SHA de `origin/main` e `origin/develop`. Faça fetch, troca de branch, merge e publicação em etapas separadas, conferindo cada resultado.
- Revise os commits exclusivos dos dois lados e a ancestralidade da última tag.

```powershell
git fetch origin --prune --tags
git --no-pager log --oneline origin/main..origin/develop
git --no-pager log --oneline origin/develop..origin/main
git --no-pager diff --stat origin/main origin/develop
git tag --list
git ls-remote --tags origin
gh pr list --base develop --state open
```

**Divergência não implica conflito.** Commits exclusivos de main exigem análise de conteúdo e ancestralidade. Não use `git merge -s ours`, squash ou cherry-pick como recuperação automática. Pare e combine com o usuário um back-merge real por PR, preservando mudanças válidas dos dois lados.

### Automação vigente

Leia os workflows antes de executar. O CD-PROD versionado dispara pelo **push da tag anotada** `vX.Y.Z`, não pelo merge em `main`, e falha se a tag não for anotada, fugir do formato, não apontar para um commit de `main` ou divergir da primeira versão do changelog. Antes da aprovação de `production`, publica as imagens e cria a GitHub Release; após a aprovação, implanta no Cloud Run com gate pré-tráfego. A primeira execução desse fluxo ainda precisa ser validada. Não crie GitHub Release manualmente como substituto da pipeline.

Não confunda esse estado transitório com a ADR 23: o disparo automático por push em `main` ainda não foi implementado. Acompanhe o run disparado pela tag, sem reutilizar cegamente o procedimento de deploy por branch.

Checks obrigatórios em `develop` e `main`: `CI result`, `Changelog updated` e `Branch policy`. O segundo exige alteração em `CHANGELOG.md` no diff do PR ou o label `skip-changelog` (seção 7); o terceiro valida a origem do PR e comenta o método de merge esperado. Rulesets sem bypass: `main` aceita só merge commit; `develop`, squash ou merge commit; rebase está desabilitado. O workflow `Merge guard` abre issue se um merge chegar com o método errado. Proteções esperadas para tags e produção: rulesets `refs/tags/v*` bloqueando atualização e exclusão (ADR 14) e environment `production` com aprovação obrigatória e restrito a tags `v*`. Resumo em [fluxo Git](../../../docs/fluxo-git.md). Confira-as somente leitura:

```powershell
gh api 'repos/{owner}/{repo}/rulesets' --jq '.[] | {id,name,target,enforcement}'
gh api 'repos/{owner}/{repo}/environments/production' --jq '{rules: [.protection_rules[].type], policy: .deployment_branch_policy}'
```

Se faltarem, registre a limitação e peça confirmação explícita antes do push da tag; não as altere sem autorização.

Confirme com o usuário os recursos e configurações obrigatórios do Cloud Run de produção, conforme README, sem imprimir segredos. Migrations, compatibilidade e recuperação seguem ADR 6; falha interrompe promoção, não dispara rollback automático.

### Pré-release validada em desenvolvimento

Antes de preparar a versão, confirme que o código a liberar já roda em desenvolvimento: o último run do CD-DEV para o HEAD de `origin/develop` terminou com sucesso e o `/api/v1/health/live` do ambiente de desenvolvimento responde `version` terminando em `+<sha curto do HEAD>`. Divergência é bloqueio; investigue antes de prosseguir.

```powershell
$devSha = git rev-parse origin/develop
gh run list --workflow cd-dev.yml --commit $devSha --json databaseId,status,conclusion
```

O PR de preparação (seção 2) gera um novo HEAD em develop; repita a conferência para ele antes do PR para main.

## 2. Preparar a versão

- `[Unreleased]` vazio = nada a liberar; pare.
- Revise categorias, duplicadas e quebras de contrato. A pessoa confirma a versão antes da preparação.
- ADR 13: quebra → MAJOR (MINOR aceitável durante `0.y.z`); `Added`/`Deprecated` → MINOR; apenas `Fixed`/`Security` → PATCH. O maior incremento aplicável vence.
- Se houver apenas `Changed` sem quebra ou outra ambiguidade de classificação, solicite decisão; não assuma incremento não definido pela ADR.
- Confirme que a tag candidata não existe localmente **nem no remoto**. Tag publicada é imutável.

Crie `feature/release-vX.Y.Z` a partir de `origin/develop`. No changelog:

1. Mova `[Unreleased]` para `[X.Y.Z] - AAAA-MM-DD`, com a data confirmada da release.
2. Crie `[Unreleased]` vazio acima e atualize os links de comparação.
3. Preserve seções publicadas.

Valide a preparação com `pre-commit-check`; commit/push autorizados → PR para develop → CI verde → aprovação → squash. Não faça commit direto em develop.

O PR de release deve corresponder às entradas preparadas. Se novas mudanças entrarem em develop antes da liberação, reavalie diff, notas e versão antes de prosseguir.

## 3. Aguardar checks e aprovação

Para cada PR, acompanhe os checks completos:

```powershell
gh pr checks <numero> --watch --interval 20
gh pr view <numero> --json headRefOid,mergeable,mergeStateStatus,reviewDecision
```

Exija `CI result` e todos os checks obrigatórios verdes para o **HEAD atual**. Nenhum check registrado ainda não significa sucesso; aguarde o registro. Falha do comando, pending ou CI ausente bloqueiam o merge. Não corte a saída de `--watch` com `head`/`Select -First`.

Registre o HEAD aprovado. Se o PR receber novos commits, reavalie checks e aprovação. Ao executar um merge autorizado, use `--match-head-commit <sha-aprovado>` para não mesclar silenciosamente outro HEAD. Autorização de bypass não dispensa essa conferência.

## 4. Liberar develop em main

```powershell
gh pr create --base main --head develop --title "Release vX.Y.Z" --body "Release vX.Y.Z. Merge commit conforme ADR 16; notas na seção correspondente do CHANGELOG."
```

- Confira o diff completo e a compatibilidade das migrations.
- Aguarde checks e aprovação conforme a seção anterior.
- Confirme com o usuário imediatamente antes do merge em `main`. Conforme o workflow vigente, o deploy de produção só dispara com o push da tag (seção 5).
- Merge com `--merge`, nunca squash/rebase; **não** use `--delete-branch` para develop.
- Registre o SHA do merge pelo PR. Esse SHA, não a ponta de main consultada posteriormente, identifica a release.

## 5. Publicar a tag anotada

Após o merge, atualize refs e confirme que o SHA registrado pertence a `origin/main`, contém a seção correta do changelog e passou pelas checagens da release.

Confira novamente a ausência da tag no remoto. Crie a tag no **SHA registrado**:

```powershell
git tag -a vX.Y.Z <sha-do-merge> -m "vX.Y.Z"
```

Confirme com o usuário antes do push imutável, que também dispara o deploy de produção; publique a tag em uma ação separada:

```powershell
git push origin vX.Y.Z
```

Verifique no remoto que a tag é anotada e aponta para o SHA esperado. Não mova, apague ou recrie tag publicada.

## 6. Verificar o deploy correspondente

Selecione runs pelo **SHA da release**, não pelo último run do workflow:

```powershell
$releaseSha = '<sha-do-merge>'
gh run list --workflow cd-prod.yml --commit $releaseSha --json databaseId,event,headBranch,headSha,status,conclusion
gh run watch <run-id> --exit-status
```

O run correto é o evento `push` da tag (`headBranch` = `vX.Y.Z`) no SHA da release. Ausência de run correspondente é bloqueio, não sinal para acompanhar outro deploy. Em falha, consulte `gh run view <run-id> --log-failed` e pare.

### Falha no run da tag

A tag publicada é imutável: nunca a mova, apague ou recrie para "redisparar" o deploy.

- **Falha transitória** (rede, GCP, runner) sem mudança de código: com autorização, reexecute o mesmo run, que mantém tag e SHA: `gh run rerun <run-id> --failed`. Acompanhe-o como acima.
- **Falha que exige correção** (código, migration, configuração versionada): a versão não foi liberada com sucesso. Corrija por hotfix e publique uma nova versão PATCH com sua própria tag; registre no changelog. Não reutilize o número da versão falha.
- Migration aplicada antes da falha não é revertida automaticamente (ADR 6); avalie compatibilidade com o usuário.

Confirme a URL e a origem CORS a partir da configuração do ambiente, sem hardcode de hostname nesta skill. Só depois do run correto terminar com sucesso, execute probes com prazo finito. Exemplo PowerShell:

```powershell
$base = '<url-confirmada-do-cloud-run>'
$deadline = [DateTimeOffset]::UtcNow.AddMinutes(2)
foreach ($path in 'live', 'ready') {
    $ok = $false
    $url = "$base/api/v1/health/$path"
    do {
        $remaining = [int][Math]::Floor(($deadline - [DateTimeOffset]::UtcNow).TotalSeconds)
        if ($remaining -le 0) { break }
        $timeout = [Math]::Min(15, $remaining)
        $response = @(curl.exe --fail-with-body --silent --show-error --connect-timeout $timeout --max-time $timeout --write-out "`n%{http_code}" $url)
        $exitCode = $LASTEXITCODE
        $response | Write-Output
        if ($exitCode -eq 0 -and $response.Count -gt 0 -and $response[-1] -eq '200') {
            $ok = $true
            break
        }
        Write-Warning "Probe $path falhou; nova tentativa dentro do prazo."
        $remaining = [int][Math]::Floor(($deadline - [DateTimeOffset]::UtcNow).TotalSeconds)
        if ($remaining -gt 0) { Start-Sleep -Seconds ([Math]::Min(5, $remaining)) }
    } while ([DateTimeOffset]::UtcNow -lt $deadline)
    if (-not $ok) { throw "Probe $path não ficou saudável dentro do prazo." }
}
```

O relógio acima mede o prazo de um script operacional, não uma regra de negócio da aplicação. Confira também o conteúdo: `live` saudável com `version` igual a `X.Y.Z+<sha curto da release>` e `ready` com PostgreSQL e migrations saudáveis. Verifique CORS por preflight da origem confirmada.

Probes pós-deploy **não substituem** o gate pré-tráfego exigido pela ADR 10 (#85).

## 7. Back-merge e encerramento

Após release/hotfix bem-sucedido, o workflow `Back-merge` abre o PR main → develop automaticamente quando o CD-PROD termina com sucesso. Confira se ele existe antes de criar outro; se não existir (workflow ainda fora de `main`, App não configurado ou falha), abra-o manualmente. Se o deploy falhar, pare para recuperação antes de continuar.

```powershell
gh pr list --base develop --head main --state open
gh pr create --base develop --head main --title "Back-merge main em develop (vX.Y.Z)" --body "Back-merge pós-release, com merge commit conforme ADR 16."
```

Revise o diff e o HEAD, rode a checagem pertinente, aguarde CI e aprovação. Merge com `--merge`, nunca squash/rebase nem `--delete-branch` para main. Conflitos exigem resolução explícita; preserve mudanças de develop e a seção publicada.

O check obrigatório `Changelog updated` falha quando o diff do back-merge não toca `CHANGELOG.md`, caso comum após release, pois develop já contém a seção publicada. O PR automático já recebe `skip-changelog` nesse caso. No PR manual, confira com `gh pr diff <numero> --name-only`; somente se `CHANGELOG.md` não estiver na lista, aplique o label: `gh pr edit <numero> --add-label skip-changelog`. Back-merge de hotfix normalmente traz a seção do hotfix e não precisa do label.

Atualize refs e confira:

```powershell
git merge-base --is-ancestor vX.Y.Z origin/develop
git --no-pager diff --stat origin/main origin/develop
```

O primeiro comando deve retornar exit 0. O diff não precisa estar vazio se develop recebeu mudanças posteriores legítimas; explique-as em vez de descartá-las.

Retorne à branch combinada com o usuário. Remova somente branches temporárias criadas nesta execução, após confirmar merge e ausência de trabalho pendente.

## Hotfix

1. Parta de `origin/main` atualizado em `hotfix/<nome>`, somente com a correção autorizada.
2. Confirme incremento conforme a compatibilidade; uma correção compatível usa PATCH, não esconda quebra sob PATCH.
3. Crie seção própria no changelog sem consumir entradas pendentes de develop; preserve-as no back-merge.
4. `pre-commit-check`, testes pertinentes e suíte completa antes do PR com código.
5. PR para main, checks/aprovação, confirmação de produção e merge commit.
6. Tag no SHA do merge, verificação do deploy e back-merge conforme as seções acima.

## Relatório

Informe versão, PRs, SHA liberado, tag anotada, run associado, resultado dos probes e ancestralidade em develop. Declare bloqueios e limitações sem dizer que etapas pendentes foram concluídas. Não continue em outra issue automaticamente.
